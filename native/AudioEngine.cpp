#define MMM_EXPORTS
#define NOMINMAX
#ifndef UNICODE
#define UNICODE
#endif
#ifndef _UNICODE
#define _UNICODE
#endif

#include <winsock2.h>
#include <windows.h>
#include <objbase.h>
#include <objidl.h>
#include <mmdeviceapi.h>
#include <audioclient.h>
#include <audiopolicy.h>
#include <endpointvolume.h>
#include <functiondiscoverykeys_devpkey.h>
#include <avrt.h>
#include <propidl.h>
#include <psapi.h>
#include <tlhelp32.h>
#include <ksmedia.h>
#include <mfapi.h>
#include <mfidl.h>
#include <mfreadwrite.h>
#include <mferror.h>
#include <wrl/client.h>

#include <algorithm>
#include <atomic>
#include <cmath>
#include <condition_variable>
#include <cstdint>
#include <cstdio>
#include <cwchar>
#include <cstring>
#include <map>
#include <memory>
#include <mutex>
#include <set>
#include <string>
#include <thread>
#include <vector>

#include "AudioEngine.h"

using Microsoft::WRL::ComPtr;

// Windows SDK 10.0.19041.0 compatibility definitions for Process Loopback
#ifndef VIRTUAL_AUDIO_DEVICE_PROCESS_LOOPBACK
#define VIRTUAL_AUDIO_DEVICE_PROCESS_LOOPBACK L"VAD\\Process_Loopback"

typedef enum AUDIOCLIENT_ACTIVATION_TYPE {
    AUDIOCLIENT_ACTIVATION_TYPE_DEFAULT = 0,
    AUDIOCLIENT_ACTIVATION_TYPE_PROCESS_LOOPBACK = 1
} AUDIOCLIENT_ACTIVATION_TYPE;

typedef enum PROCESS_LOOPBACK_MODE {
    PROCESS_LOOPBACK_MODE_INCLUDE_TARGET_PROCESS_TREE = 0,
    PROCESS_LOOPBACK_MODE_EXCLUDE_TARGET_PROCESS_TREE = 1
} PROCESS_LOOPBACK_MODE;

typedef struct AUDIOCLIENT_PROCESS_LOOPBACK_PARAMS {
    DWORD TargetProcessId;
    PROCESS_LOOPBACK_MODE ProcessLoopbackMode;
} AUDIOCLIENT_PROCESS_LOOPBACK_PARAMS;

typedef struct AUDIOCLIENT_ACTIVATION_PARAMS {
    AUDIOCLIENT_ACTIVATION_TYPE ActivationType;
    union {
        AUDIOCLIENT_PROCESS_LOOPBACK_PARAMS ProcessLoopbackParams;
    };
} AUDIOCLIENT_ACTIVATION_PARAMS;
#endif

#ifndef AUDCLNT_STREAMFLAGS_AUTOCONVERTPCM
#define AUDCLNT_STREAMFLAGS_AUTOCONVERTPCM 0x80000000
#endif
#ifndef AUDCLNT_STREAMFLAGS_SRC_DEFAULT_QUALITY
#define AUDCLNT_STREAMFLAGS_SRC_DEFAULT_QUALITY 0x08000000
#endif

static_assert(sizeof(AUDIOCLIENT_ACTIVATION_PARAMS) == 12, "Unexpected AUDIOCLIENT_ACTIVATION_PARAMS size");

namespace {

constexpr int kOutChannels = 2;
constexpr int kMaxRingMs = 250;

void CopyWide(wchar_t* dst, size_t dstChars, const std::wstring& src) {
    if (!dst || dstChars == 0) return;
    size_t n = std::min(dstChars - 1, src.size());
    if (n > 0) wmemcpy(dst, src.data(), n);
    dst[n] = L'\0';
}

void FormatHrError(wchar_t* errBuf, int errBufChars, const wchar_t* prefix, HRESULT hr) {
    if (!errBuf || errBufChars <= 0) return;
    _snwprintf_s(errBuf, errBufChars, _TRUNCATE, L"%s (HRESULT=0x%08X)", prefix, static_cast<unsigned>(hr));
}

bool ContainsCaseInsensitive(const std::wstring& haystack, const wchar_t* needle) {
    if (!needle || !*needle) return false;
    std::wstring h = haystack;
    std::wstring n = needle;
    std::transform(h.begin(), h.end(), h.begin(), ::towlower);
    std::transform(n.begin(), n.end(), n.begin(), ::towlower);
    return h.find(n) != std::wstring::npos;
}

bool IsVirtualCableName(const std::wstring& name) {
    return ContainsCaseInsensitive(name, L"cable input") ||
           ContainsCaseInsensitive(name, L"cable output") ||
           ContainsCaseInsensitive(name, L"vb-audio") ||
           ContainsCaseInsensitive(name, L"voicemeeter") ||
           ContainsCaseInsensitive(name, L"virtual cable");
}

struct ScopedCom {
    HRESULT hr = E_FAIL;
    bool initialized = false;
    explicit ScopedCom(DWORD coinit = COINIT_MULTITHREADED) {
        hr = CoInitializeEx(nullptr, coinit);
        initialized = (hr == S_OK || hr == S_FALSE);
    }
    ~ScopedCom() {
        if (initialized) CoUninitialize();
    }
};

struct ScopedHandle {
    HANDLE h = nullptr;
    ScopedHandle() = default;
    explicit ScopedHandle(HANDLE handle) : h(handle) {}
    ~ScopedHandle() {
        if (h) CloseHandle(h);
    }
    ScopedHandle(const ScopedHandle&) = delete;
    ScopedHandle& operator=(const ScopedHandle&) = delete;
    operator HANDLE() const { return h; }
};

struct ScopedTaskMem {
    void* ptr = nullptr;
    explicit ScopedTaskMem(void* p) : ptr(p) {}
    ~ScopedTaskMem() {
        if (ptr) CoTaskMemFree(ptr);
    }
    ScopedTaskMem(const ScopedTaskMem&) = delete;
    ScopedTaskMem& operator=(const ScopedTaskMem&) = delete;
};

struct FormatInfo {
    bool isFloat = false;
    int bitsPerSample = 0;
    int channels = 0;
    int blockAlign = 0;
    uint32_t sampleRate = 0;
};

FormatInfo ParseWaveFormat(const WAVEFORMATEX* fmt) {
    FormatInfo info{};
    if (!fmt) return info;
    info.channels = fmt->nChannels;
    info.bitsPerSample = fmt->wBitsPerSample;
    info.blockAlign = fmt->nBlockAlign;
    info.sampleRate = fmt->nSamplesPerSec;

    if (fmt->wFormatTag == WAVE_FORMAT_IEEE_FLOAT) {
        info.isFloat = true;
    } else if (fmt->wFormatTag == WAVE_FORMAT_PCM) {
        info.isFloat = false;
    } else if (fmt->wFormatTag == WAVE_FORMAT_EXTENSIBLE && fmt->cbSize >= 22) {
        const auto* ext = reinterpret_cast<const WAVEFORMATEXTENSIBLE*>(fmt);
        if (IsEqualGUID(ext->SubFormat, KSDATAFORMAT_SUBTYPE_IEEE_FLOAT)) {
            info.isFloat = true;
        } else {
            info.isFloat = false;
        }
    }
    return info;
}

WAVEFORMATEX MakeStereoFloatFormat(uint32_t sampleRate) {
    WAVEFORMATEX w{};
    w.wFormatTag = WAVE_FORMAT_IEEE_FLOAT;
    w.nChannels = kOutChannels;
    w.nSamplesPerSec = sampleRate;
    w.wBitsPerSample = 32;
    w.nBlockAlign = static_cast<WORD>(kOutChannels * 4);
    w.nAvgBytesPerSec = sampleRate * w.nBlockAlign;
    w.cbSize = 0;
    return w;
}

WAVEFORMATEX MakeStereoPcm16Format(uint32_t sampleRate) {
    WAVEFORMATEX w{};
    w.wFormatTag = WAVE_FORMAT_PCM;
    w.nChannels = kOutChannels;
    w.nSamplesPerSec = sampleRate;
    w.wBitsPerSample = 16;
    w.nBlockAlign = static_cast<WORD>(kOutChannels * 2);
    w.nAvgBytesPerSec = sampleRate * w.nBlockAlign;
    w.cbSize = 0;
    return w;
}

// Converts raw interleaved frames from FormatInfo to stereo float32 (2 channels per frame).
void DecodeToStereoFloat(const BYTE* data, uint32_t frames, const FormatInfo& fmt, bool isSilent, std::vector<float>& out) {
    out.resize(static_cast<size_t>(frames) * kOutChannels);
    if (isSilent || !data || frames == 0 || fmt.channels <= 0 || fmt.blockAlign <= 0) {
        std::fill(out.begin(), out.end(), 0.0f);
        return;
    }

    const int bytesPerSample = fmt.bitsPerSample / 8;
    for (uint32_t i = 0; i < frames; ++i) {
        const BYTE* frame = data + static_cast<size_t>(i) * fmt.blockAlign;
        auto readChannel = [&](int ch) -> float {
            if (ch >= fmt.channels) return 0.0f;
            const BYTE* p = frame + static_cast<size_t>(ch) * bytesPerSample;
            if (fmt.isFloat && fmt.bitsPerSample == 32) {
                float v = 0.0f;
                std::memcpy(&v, p, sizeof(float));
                if (!std::isfinite(v)) return 0.0f;
                return v;
            }
            if (!fmt.isFloat && fmt.bitsPerSample == 16) {
                int16_t v = 0;
                std::memcpy(&v, p, sizeof(int16_t));
                return static_cast<float>(v) / 32768.0f;
            }
            if (!fmt.isFloat && fmt.bitsPerSample == 24) {
                int32_t v = (static_cast<int32_t>(p[0]) << 8) |
                            (static_cast<int32_t>(p[1]) << 16) |
                            (static_cast<int32_t>(p[2]) << 24);
                return static_cast<float>(v) / 2147483648.0f;
            }
            if (!fmt.isFloat && fmt.bitsPerSample == 32) {
                int32_t v = 0;
                std::memcpy(&v, p, sizeof(int32_t));
                return static_cast<float>(v) / 2147483648.0f;
            }
            return 0.0f;
        };

        float l = 0.0f, r = 0.0f;
        if (fmt.channels == 1) {
            l = r = readChannel(0);
        } else {
            l = readChannel(0);
            r = readChannel(1);
        }
        out[static_cast<size_t>(i) * 2] = l;
        out[static_cast<size_t>(i) * 2 + 1] = r;
    }
}

void EncodeStereoFloatToFormat(const float* src, uint32_t frames, const FormatInfo& fmt, BYTE* dst) {
    if (!dst || frames == 0 || fmt.channels <= 0 || fmt.blockAlign <= 0) return;
    std::memset(dst, 0, static_cast<size_t>(frames) * fmt.blockAlign);
    const int bytesPerSample = fmt.bitsPerSample / 8;

    for (uint32_t i = 0; i < frames; ++i) {
        float l = std::max(-1.0f, std::min(1.0f, src[static_cast<size_t>(i) * 2]));
        float r = std::max(-1.0f, std::min(1.0f, src[static_cast<size_t>(i) * 2 + 1]));
        BYTE* frame = dst + static_cast<size_t>(i) * fmt.blockAlign;

        auto writeChannel = [&](int ch, float v) {
            if (ch >= fmt.channels) return;
            BYTE* p = frame + static_cast<size_t>(ch) * bytesPerSample;
            if (fmt.isFloat && fmt.bitsPerSample == 32) {
                std::memcpy(p, &v, sizeof(float));
            } else if (!fmt.isFloat && fmt.bitsPerSample == 16) {
                int16_t s = static_cast<int16_t>(std::lrintf(v * 32767.0f));
                std::memcpy(p, &s, sizeof(int16_t));
            } else if (!fmt.isFloat && fmt.bitsPerSample == 24) {
                int32_t s = static_cast<int32_t>(std::lrintf(v * 8388607.0f));
                p[0] = static_cast<BYTE>(s & 0xFF);
                p[1] = static_cast<BYTE>((s >> 8) & 0xFF);
                p[2] = static_cast<BYTE>((s >> 16) & 0xFF);
            } else if (!fmt.isFloat && fmt.bitsPerSample == 32) {
                int32_t s = static_cast<int32_t>(std::llrint(static_cast<double>(v) * 2147483647.0));
                std::memcpy(p, &s, sizeof(int32_t));
            }
        };

        if (fmt.channels == 1) {
            writeChannel(0, 0.5f * (l + r));
        } else {
            writeChannel(0, l);
            writeChannel(1, r);
        }
    }
}

void LinearResampleStereo(const std::vector<float>& in, uint32_t inRate, uint32_t outRate, std::vector<float>& out) {
    if (in.empty()) {
        out.clear();
        return;
    }
    if (inRate == outRate || inRate == 0 || outRate == 0) {
        out = in;
        return;
    }
    size_t inFrames = in.size() / 2;
    if (inFrames <= 1) {
        out = in;
        return;
    }
    double ratio = static_cast<double>(outRate) / static_cast<double>(inRate);
    size_t outFrames = std::max<size_t>(1, static_cast<size_t>(std::llround(static_cast<double>(inFrames) * ratio)));
    out.resize(outFrames * 2);
    for (size_t i = 0; i < outFrames; ++i) {
        double srcPos = (static_cast<double>(i) / static_cast<double>(outFrames)) * static_cast<double>(inFrames - 1);
        size_t idx = static_cast<size_t>(srcPos);
        size_t next = std::min(inFrames - 1, idx + 1);
        float frac = static_cast<float>(srcPos - static_cast<double>(idx));
        out[i * 2] = in[idx * 2] * (1.0f - frac) + in[next * 2] * frac;
        out[i * 2 + 1] = in[idx * 2 + 1] * (1.0f - frac) + in[next * 2 + 1] * frac;
    }
}

class FloatRingBuffer {
public:
    void Resize(size_t capacityFrames) {
        AcquireSRWLockExclusive(&lock_);
        capacity_ = std::max<size_t>(capacityFrames, 1024);
        data_.assign(capacity_ * kOutChannels, 0.0f);
        readPos_ = 0;
        writePos_ = 0;
        size_ = 0;
        ReleaseSRWLockExclusive(&lock_);
    }

    void Clear() {
        AcquireSRWLockExclusive(&lock_);
        readPos_ = 0;
        writePos_ = 0;
        size_ = 0;
        ReleaseSRWLockExclusive(&lock_);
    }

    void Push(const float* stereoSamples, size_t frames) {
        if (!stereoSamples || frames == 0) return;
        AcquireSRWLockExclusive(&lock_);
        if (capacity_ == 0) {
            ReleaseSRWLockExclusive(&lock_);
            return;
        }
        // If incoming chunk is larger than capacity, keep only its tail
        if (frames >= capacity_) {
            stereoSamples += (frames - capacity_) * kOutChannels;
            frames = capacity_;
            readPos_ = 0;
            writePos_ = 0;
            size_ = 0;
        }
        // Drop oldest frames if overflowing
        if (size_ + frames > capacity_) {
            size_t drop = (size_ + frames) - capacity_;
            readPos_ = (readPos_ + drop) % capacity_;
            size_ -= drop;
        }
        size_t first = std::min(frames, capacity_ - writePos_);
        std::memcpy(&data_[writePos_ * kOutChannels], stereoSamples, first * kOutChannels * sizeof(float));
        size_t second = frames - first;
        if (second > 0) {
            std::memcpy(&data_[0], stereoSamples + first * kOutChannels, second * kOutChannels * sizeof(float));
        }
        writePos_ = (writePos_ + frames) % capacity_;
        size_ += frames;
        ReleaseSRWLockExclusive(&lock_);
    }

    // Pops up to `frames` stereo frames; trims excess latency if buffered > maxFrames.
    // Zero-fills remaining frames on underrun.
    size_t BufferedFrames() {
        AcquireSRWLockShared(&lock_);
        size_t s = size_;
        ReleaseSRWLockShared(&lock_);
        return s;
    }

    size_t Pop(float* dstStereo, size_t frames) {
        if (!dstStereo || frames == 0) return 0;
        AcquireSRWLockExclusive(&lock_);
        size_t avail = std::min(frames, size_);
        if (avail > 0) {
            size_t first = std::min(avail, capacity_ - readPos_);
            std::memcpy(dstStereo, &data_[readPos_ * kOutChannels], first * kOutChannels * sizeof(float));
            size_t second = avail - first;
            if (second > 0) {
                std::memcpy(dstStereo + first * kOutChannels, &data_[0], second * kOutChannels * sizeof(float));
            }
            readPos_ = (readPos_ + avail) % capacity_;
            size_ -= avail;
        }
        ReleaseSRWLockExclusive(&lock_);
        return avail;
    }

    size_t PopWithDriftTrim(float* dstStereo, size_t frames, size_t maxBufferedFrames, size_t targetBufferedFrames) {
        if (!dstStereo || frames == 0) return 0;
        AcquireSRWLockExclusive(&lock_);
        if (size_ > maxBufferedFrames && maxBufferedFrames > targetBufferedFrames) {
            size_t drop = size_ - targetBufferedFrames;
            readPos_ = (readPos_ + drop) % capacity_;
            size_ -= drop;
        }
        size_t avail = std::min(frames, size_);
        if (avail > 0) {
            size_t first = std::min(avail, capacity_ - readPos_);
            std::memcpy(dstStereo, &data_[readPos_ * kOutChannels], first * kOutChannels * sizeof(float));
            size_t second = avail - first;
            if (second > 0) {
                std::memcpy(dstStereo + first * kOutChannels, &data_[0], second * kOutChannels * sizeof(float));
            }
            readPos_ = (readPos_ + avail) % capacity_;
            size_ -= avail;
        }
        ReleaseSRWLockExclusive(&lock_);

        if (avail < frames) {
            std::memset(dstStereo + avail * kOutChannels, 0, (frames - avail) * kOutChannels * sizeof(float));
        }
        return avail;
    }

private:
    SRWLOCK lock_ = SRWLOCK_INIT;
    std::vector<float> data_;
    size_t capacity_ = 0;
    size_t readPos_ = 0;
    size_t writePos_ = 0;
    size_t size_ = 0;
};

class ProcessLoopbackActivationHandler final : public IActivateAudioInterfaceCompletionHandler, public IAgileObject {
public:
    ProcessLoopbackActivationHandler() : doneEvent_(CreateEventW(nullptr, TRUE, FALSE, nullptr)) {}
    ~ProcessLoopbackActivationHandler() {
        if (doneEvent_) CloseHandle(doneEvent_);
    }

    STDMETHODIMP QueryInterface(REFIID riid, void** ppvObject) override {
        if (!ppvObject) return E_POINTER;
        *ppvObject = nullptr;
        if (IsEqualIID(riid, __uuidof(IUnknown)) ||
            IsEqualIID(riid, __uuidof(IActivateAudioInterfaceCompletionHandler))) {
            *ppvObject = static_cast<IActivateAudioInterfaceCompletionHandler*>(this);
            AddRef();
            return S_OK;
        }
        if (IsEqualIID(riid, __uuidof(IAgileObject))) {
            *ppvObject = static_cast<IAgileObject*>(this);
            AddRef();
            return S_OK;
        }
        return E_NOINTERFACE;
    }

    STDMETHODIMP_(ULONG) AddRef() override {
        return InterlockedIncrement(&refCount_);
    }

    STDMETHODIMP_(ULONG) Release() override {
        ULONG ref = InterlockedDecrement(&refCount_);
        if (ref == 0) delete this;
        return ref;
    }

    STDMETHODIMP ActivateCompleted(IActivateAudioInterfaceAsyncOperation* activateOperation) override {
        if (activateOperation) {
            HRESULT hrActivate = E_FAIL;
            ComPtr<IUnknown> unk;
            HRESULT hr = activateOperation->GetActivateResult(&hrActivate, &unk);
            if (SUCCEEDED(hr) && SUCCEEDED(hrActivate) && unk) {
                activateResultHr_ = unk.As(&audioClient_);
            } else {
                activateResultHr_ = FAILED(hr) ? hr : hrActivate;
            }
        } else {
            activateResultHr_ = E_POINTER;
        }
        if (doneEvent_) SetEvent(doneEvent_);
        return S_OK;
    }

    HRESULT Wait(DWORD timeoutMs) {
        if (!doneEvent_) return E_FAIL;
        DWORD res = WaitForSingleObject(doneEvent_, timeoutMs);
        if (res != WAIT_OBJECT_0) return HRESULT_FROM_WIN32(ERROR_TIMEOUT);
        return activateResultHr_;
    }

    ComPtr<IAudioClient> GetClient() const { return audioClient_; }

private:
    volatile LONG refCount_ = 1;
    HANDLE doneEvent_ = nullptr;
    HRESULT activateResultHr_ = E_FAIL;
    ComPtr<IAudioClient> audioClient_;
};

HRESULT ActivateProcessLoopbackClient(uint32_t targetPid, bool excludeTree, ComPtr<IAudioClient>& outClient) {
    outClient.Reset();

    AUDIOCLIENT_ACTIVATION_PARAMS params{};
    params.ActivationType = AUDIOCLIENT_ACTIVATION_TYPE_PROCESS_LOOPBACK;
    params.ProcessLoopbackParams.TargetProcessId = targetPid;
    params.ProcessLoopbackParams.ProcessLoopbackMode = excludeTree
        ? PROCESS_LOOPBACK_MODE_EXCLUDE_TARGET_PROCESS_TREE
        : PROCESS_LOOPBACK_MODE_INCLUDE_TARGET_PROCESS_TREE;

    PROPVARIANT activateParams{};
    activateParams.vt = VT_BLOB;
    activateParams.blob.cbSize = sizeof(params);
    activateParams.blob.pBlobData = reinterpret_cast<BYTE*>(&params);

    ComPtr<ProcessLoopbackActivationHandler> handler;
    handler.Attach(new ProcessLoopbackActivationHandler());

    ComPtr<IActivateAudioInterfaceAsyncOperation> op;
    HRESULT hr = ActivateAudioInterfaceAsync(
        VIRTUAL_AUDIO_DEVICE_PROCESS_LOOPBACK,
        __uuidof(IAudioClient),
        &activateParams,
        handler.Get(),
        &op);
    if (FAILED(hr)) return hr;

    hr = handler->Wait(5000);
    if (FAILED(hr)) return hr;

    outClient = handler->GetClient();
    return outClient ? S_OK : E_FAIL;
}

std::wstring GetDeviceFriendlyName(IMMDevice* dev) {
    if (!dev) return L"";
    ComPtr<IPropertyStore> store;
    if (FAILED(dev->OpenPropertyStore(STGM_READ, &store))) return L"";
    PROPVARIANT var;
    PropVariantInit(&var);
    std::wstring name;
    if (SUCCEEDED(store->GetValue(PKEY_Device_FriendlyName, &var)) && var.vt == VT_LPWSTR && var.pwszVal) {
        name = var.pwszVal;
    }
    PropVariantClear(&var);
    return name;
}

std::wstring GetDeviceIdString(IMMDevice* dev) {
    if (!dev) return L"";
    LPWSTR id = nullptr;
    if (FAILED(dev->GetId(&id)) || !id) return L"";
    ScopedTaskMem guard(id);
    return std::wstring(id);
}

HRESULT OpenDeviceByIdOrDefault(IMMDeviceEnumerator* en, EDataFlow flow, const wchar_t* deviceId, ComPtr<IMMDevice>& outDev) {
    outDev.Reset();
    if (deviceId && *deviceId) {
        return en->GetDevice(deviceId, &outDev);
    }
    return en->GetDefaultAudioEndpoint(flow, eConsole, &outDev);
}

std::wstring GetProcessExeName(uint32_t pid) {
    if (pid == 0) return L"";
    HANDLE h = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, FALSE, pid);
    if (!h) return L"";
    wchar_t path[MAX_PATH * 2]{};
    DWORD len = _countof(path);
    std::wstring name;
    if (QueryFullProcessImageNameW(h, 0, path, &len) && len > 0) {
        std::wstring full(path, len);
        size_t slash = full.find_last_of(L"\\/");
        name = (slash != std::wstring::npos) ? full.substr(slash + 1) : full;
    }
    CloseHandle(h);
    return name;
}

struct EnumWindowsContext {
    std::map<uint32_t, std::wstring>* titles;
    uint32_t selfPid;
};

BOOL CALLBACK EnumWindowsProc(HWND hwnd, LPARAM lParam) {
    auto* ctx = reinterpret_cast<EnumWindowsContext*>(lParam);
    if (!IsWindowVisible(hwnd)) return TRUE;
    int len = GetWindowTextLengthW(hwnd);
    if (len <= 0) return TRUE;
    DWORD pid = 0;
    GetWindowThreadProcessId(hwnd, &pid);
    if (pid == 0 || pid == ctx->selfPid) return TRUE;

    std::wstring title(len + 1, L'\0');
    GetWindowTextW(hwnd, &title[0], len + 1);
    title.resize(wcslen(title.c_str()));
    if (title.empty()) return TRUE;

    // Skip shell noise windows
    if (title == L"Program Manager" || title == L"Settings" || title == L"Microsoft Text Input Application") {
        return TRUE;
    }

    auto it = ctx->titles->find(pid);
    if (it == ctx->titles->end() || it->second.empty()) {
        (*ctx->titles)[pid] = title;
    }
    return TRUE;
}

float SoftLimit(float x, float thresh = 0.90f, float ceiling = 1.0f) {
    float ax = std::fabs(x);
    if (ax <= thresh) return x;
    float sign = (x >= 0.0f) ? 1.0f : -1.0f;
    float range = std::max(0.01f, ceiling - thresh);
    float excess = (ax - thresh) / range;
    return sign * (thresh + range * std::tanh(excess));
}

// Broadcast stereo-linked true-peak-style limiter (fast 0.5ms attack, smooth 80ms release)
class BroadcastPeakLimiter {
public:
    explicit BroadcastPeakLimiter(uint32_t sampleRate) {
        if (sampleRate < 8000) sampleRate = 48000;
        attackCoeff_ = 1.0f - std::exp(-1.0f / (0.0005f * static_cast<float>(sampleRate)));
        releaseCoeff_ = 1.0f - std::exp(-1.0f / (0.080f * static_cast<float>(sampleRate)));
    }

    void ProcessSample(float inL, float inR, float threshDb, float& outL, float& outR) {
        float clampedDb = std::max(-12.0f, std::min(-0.1f, threshDb));
        float ceiling = std::pow(10.0f, clampedDb / 20.0f);
        float peak = std::max(std::fabs(inL), std::fabs(inR));
        float targetGain = (peak > ceiling && peak > 1e-6f) ? (ceiling / peak) : 1.0f;
        float coeff = (targetGain < curGain_) ? attackCoeff_ : releaseCoeff_;
        curGain_ += (targetGain - curGain_) * coeff;
        float softCeil = std::min(0.99f, ceiling * 1.015f);
        float softKnee = ceiling * 0.94f;
        outL = SoftLimit(inL * curGain_, softKnee, softCeil);
        outR = SoftLimit(inR * curGain_, softKnee, softCeil);
    }

private:
    float attackCoeff_ = 0.04f;
    float releaseCoeff_ = 0.00025f;
    float curGain_ = 1.0f;
};

// ITU-R BS.1770-4 / EBU R128 K-weighting filter pair for accurate perceived loudness measurement
struct KWeightFilter {
    double b0 = 1.0, b1 = 0.0, b2 = 0.0, a1 = 0.0, a2 = 0.0;
    double z1L = 0.0, z2L = 0.0, z1R = 0.0, z2R = 0.0;

    void Reset() { z1L = z2L = z1R = z2R = 0.0; }

    inline void Process(float inL, float inR, float& outL, float& outR) {
        double yL = b0 * inL + z1L;
        z1L = b1 * inL - a1 * yL + z2L;
        z2L = b2 * inL - a2 * yL;
        outL = static_cast<float>(yL);

        double yR = b0 * inR + z1R;
        z1R = b1 * inR - a1 * yR + z2R;
        z2R = b2 * inR - a2 * yR;
        outR = static_cast<float>(yR);
    }
};

struct KWeightCascade {
    KWeightFilter stage1; // +4 dB high-shelf pre-filter
    KWeightFilter stage2; // ~38 Hz RLB high-pass

    void Configure(uint32_t sampleRate) {
        if (sampleRate < 8000) sampleRate = 48000;
        const double fs = static_cast<double>(sampleRate);
        const double pi = 3.14159265358979323846;

        // Stage 1: Acoustic head-model high-shelf (BS.1770-4 coefficients generalized for fs)
        {
            const double f0 = 1681.974450955533;
            const double G = 3.999843853973347;
            const double Q = 0.7071752369554196;
            const double K = std::tan(pi * f0 / fs);
            const double Vh = std::pow(10.0, G / 20.0);
            const double Vb = std::pow(Vh, 0.4996667741545416);
            const double a0 = 1.0 + K / Q + K * K;
            stage1.b0 = (Vh + Vb * K / Q + K * K) / a0;
            stage1.b1 = 2.0 * (K * K - Vh) / a0;
            stage1.b2 = (Vh - Vb * K / Q + K * K) / a0;
            stage1.a1 = 2.0 * (K * K - 1.0) / a0;
            stage1.a2 = (1.0 - K / Q + K * K) / a0;
            stage1.Reset();
        }
        // Stage 2: Revised Low-frequency B-weighting high-pass (~38.135 Hz)
        {
            const double f0 = 38.13547087602444;
            const double Q = 0.5003270373238773;
            const double K = std::tan(pi * f0 / fs);
            const double a0 = 1.0 + K / Q + K * K;
            stage2.b0 = 1.0 / a0;
            stage2.b1 = -2.0 / a0;
            stage2.b2 = 1.0 / a0;
            stage2.a1 = 2.0 * (K * K - 1.0) / a0;
            stage2.a2 = (1.0 - K / Q + K * K) / a0;
            stage2.Reset();
        }
    }

    inline double ProcessEnergy(float inL, float inR) {
        float tL = 0.0f, tR = 0.0f, yL = 0.0f, yR = 0.0f;
        stage1.Process(inL, inR, tL, tR);
        stage2.Process(tL, tR, yL, yR);
        return static_cast<double>(yL) * static_cast<double>(yL) +
               static_cast<double>(yR) * static_cast<double>(yR);
    }
};

struct ChannelFadeState {
    uint64_t lastFadeGen = 0;
    int fadeType = 0; // 0=None, 1=FadeIn, 2=FadeOut, 3=FadeOutCompleted (latched 0.0f until next fadeGen)
    size_t samplesDone = 0;
    size_t samplesTotal = 0;
    float curTrackGain = 1.0f;
    float curEnv = 1.0f;
    float fadeStartEnv = 1.0f;

    void Sync(uint64_t fadeGen, int type, int durationMs, uint32_t sampleRate) {
        if (fadeGen == lastFadeGen) return;
        lastFadeGen = fadeGen;
        fadeType = type;
        samplesDone = 0;
        samplesTotal = std::max<size_t>(1, (static_cast<size_t>(std::max(10, durationMs)) * static_cast<size_t>(sampleRate)) / 1000);
        if (type == 1) {
            curEnv = 0.0f;
            fadeStartEnv = 0.0f;
        } else if (type == 2) {
            fadeStartEnv = curEnv;
        } else if (type == 0) {
            curEnv = 1.0f;
            fadeStartEnv = 1.0f;
        } else if (type == 3) {
            curEnv = 0.0f;
            fadeStartEnv = 0.0f;
        }
    }

    // Returns true if a FadeOut just completed on this sample
    inline bool NextFadeGain(float& outGain, bool advanceFadeIn = true, bool advanceFadeOut = true) {
        if (fadeType == 1) {
            float u = std::min(1.0f, static_cast<float>(samplesDone) / static_cast<float>(std::max<size_t>(1, samplesTotal)));
            curEnv = std::sin(u * 1.57079632679f);
            if (advanceFadeIn) {
                ++samplesDone;
                if (samplesDone >= samplesTotal) {
                    fadeType = 0;
                    curEnv = 1.0f;
                }
            }
            outGain = curEnv;
            return false;
        }
        if (fadeType == 2) {
            float u = std::min(1.0f, static_cast<float>(samplesDone) / static_cast<float>(std::max<size_t>(1, samplesTotal)));
            curEnv = fadeStartEnv * std::cos(u * 1.57079632679f);
            outGain = curEnv;
            if (advanceFadeOut) {
                ++samplesDone;
                if (samplesDone >= samplesTotal) {
                    fadeType = 3; // Latch permanently at 0.0f until next fadeGen (fixes 0.01s tail blast!)
                    curEnv = 0.0f;
                    outGain = 0.0f;
                    return true;
                }
            }
            return false;
        }
        if (fadeType == 3) {
            curEnv = 0.0f;
            outGain = 0.0f;
            return false;
        }
        curEnv = 1.0f;
        outGain = 1.0f;
        return false;
    }
};

float SmoothPeak(float prev, float blockPeak, float decayPerBlock) {
    if (blockPeak > prev) return blockPeak;
    return std::max(blockPeak, prev * decayPerBlock);
}

constexpr int kEqBandCount = 20;
constexpr float kEqFreqs[kEqBandCount] = {
    31.0f, 44.0f, 63.0f, 88.0f, 125.0f,
    180.0f, 250.0f, 355.0f, 500.0f, 710.0f,
    1000.0f, 1400.0f, 2000.0f, 2800.0f, 4000.0f,
    5600.0f, 8000.0f, 11300.0f, 16000.0f, 19500.0f
};

class MusicEqProcessor {
public:
    MusicEqProcessor() { Reset(); }

    void Reset() {
        for (int i = 0; i < kEqBandCount; ++i) {
            b_[i].z1L = b_[i].z2L = b_[i].z1R = b_[i].z2R = 0.0f;
        }
    }

    void Configure(uint32_t sampleRate, const float* gainsDb, float preampDb, float stereoWidth) {
        if (sampleRate < 8000) sampleRate = 48000;
        const float sr = static_cast<float>(sampleRate);
        const float maxFc = sr * 0.45f;
        const double pi = 3.14159265358979323846;

        preampLinear_ = std::pow(10.0f, std::max(-24.0f, std::min(24.0f, preampDb)) / 20.0f);
        stereoWidth_ = std::max(0.0f, std::min(2.0f, stereoWidth));

        for (int i = 0; i < kEqBandCount; ++i) {
            float g = gainsDb ? std::max(-24.0f, std::min(24.0f, gainsDb[i])) : 0.0f;
            Biquad& q = b_[i];
            if (std::fabs(g) < 0.05f) {
                q.active = false;
                q.z1L = q.z2L = q.z1R = q.z2R = 0.0f;
                continue;
            }
            q.active = true;

            double fc = std::min(static_cast<double>(maxFc), static_cast<double>(kEqFreqs[i]));
            double A = std::pow(10.0, static_cast<double>(g) / 40.0);
            double w0 = 2.0 * pi * fc / static_cast<double>(sr);
            double cosw0 = std::cos(w0);
            double sinw0 = std::sin(w0);

            double b0 = 1.0, b1 = 0.0, b2 = 0.0, a0 = 1.0, a1 = 0.0, a2 = 0.0;
            if (i == 0) {
                // Low-shelf (<31 Hz)
                double alpha = (sinw0 / 2.0) * std::sqrt(2.0);
                double twoSqrtAAlpha = 2.0 * std::sqrt(A) * alpha;
                b0 = A * ((A + 1.0) - (A - 1.0) * cosw0 + twoSqrtAAlpha);
                b1 = 2.0 * A * ((A - 1.0) - (A + 1.0) * cosw0);
                b2 = A * ((A + 1.0) - (A - 1.0) * cosw0 - twoSqrtAAlpha);
                a0 = (A + 1.0) + (A - 1.0) * cosw0 + twoSqrtAAlpha;
                a1 = -2.0 * ((A - 1.0) + (A + 1.0) * cosw0);
                a2 = (A + 1.0) + (A - 1.0) * cosw0 - twoSqrtAAlpha;
            } else if (i == kEqBandCount - 1) {
                // High-shelf (>22k / air band)
                double alpha = (sinw0 / 2.0) * std::sqrt(2.0);
                double twoSqrtAAlpha = 2.0 * std::sqrt(A) * alpha;
                b0 = A * ((A + 1.0) + (A - 1.0) * cosw0 + twoSqrtAAlpha);
                b1 = -2.0 * A * ((A - 1.0) + (A + 1.0) * cosw0);
                b2 = A * ((A + 1.0) + (A - 1.0) * cosw0 - twoSqrtAAlpha);
                a0 = (A + 1.0) - (A - 1.0) * cosw0 + twoSqrtAAlpha;
                a1 = 2.0 * ((A - 1.0) - (A + 1.0) * cosw0);
                a2 = (A + 1.0) - (A - 1.0) * cosw0 - twoSqrtAAlpha;
            } else {
                // Peaking EQ (~1/2 octave Q for smooth 20-band overlap)
                double Q = 2.15;
                double alpha = sinw0 / (2.0 * Q);
                b0 = 1.0 + alpha * A;
                b1 = -2.0 * cosw0;
                b2 = 1.0 - alpha * A;
                a0 = 1.0 + alpha / A;
                a1 = -2.0 * cosw0;
                a2 = 1.0 - alpha / A;
            }

            if (std::fabs(a0) < 1e-12) {
                q.active = false;
                continue;
            }
            q.b0 = static_cast<float>(b0 / a0);
            q.b1 = static_cast<float>(b1 / a0);
            q.b2 = static_cast<float>(b2 / a0);
            q.a1 = static_cast<float>(a1 / a0);
            q.a2 = static_cast<float>(a2 / a0);
        }
    }

    void ProcessStereo(float* buf, size_t frames) {
        if (!buf || frames == 0) return;
        for (size_t f = 0; f < frames; ++f) {
            float l = buf[f * 2];
            float r = buf[f * 2 + 1];

            for (int i = 0; i < kEqBandCount; ++i) {
                Biquad& q = b_[i];
                if (!q.active) continue;
                float outL = q.b0 * l + q.z1L;
                q.z1L = q.b1 * l - q.a1 * outL + q.z2L;
                q.z2L = q.b2 * l - q.a2 * outL;
                float outR = q.b0 * r + q.z1R;
                q.z1R = q.b1 * r - q.a1 * outR + q.z2R;
                q.z2R = q.b2 * r - q.a2 * outR;
                l = outL;
                r = outR;
            }

            l *= preampLinear_;
            r *= preampLinear_;

            if (std::fabs(stereoWidth_ - 1.0f) > 0.005f) {
                float mid = 0.5f * (l + r);
                float side = 0.5f * (l - r) * stereoWidth_;
                l = mid + side;
                r = mid - side;
            }

            if (!std::isfinite(l) || !std::isfinite(r)) {
                Reset();
                l = r = 0.0f;
            }
            buf[f * 2] = l;
            buf[f * 2 + 1] = r;
        }
    }

private:
    struct Biquad {
        bool active = false;
        float b0 = 1.0f, b1 = 0.0f, b2 = 0.0f, a1 = 0.0f, a2 = 0.0f;
        float z1L = 0.0f, z2L = 0.0f, z1R = 0.0f, z2R = 0.0f;
    };
    Biquad b_[kEqBandCount]{};
    float preampLinear_ = 1.0f;
    float stereoWidth_ = 1.0f;
};

// 6ms lookahead dynamic-mic-style noise suppressor & soft downward expander.
// Combines a 90Hz Butterworth rumble HPF, speech-band sidechain detector (180Hz-4.2kHz),
// adjustable 0%-100% threshold/floor/hold/release, and closed-gate hiss dampening (3.2kHz).
// Never chops off first consonants (s/f/h/p/t) and never clicks when toggled.
class MicLookaheadExpander {
public:
    explicit MicLookaheadExpander(uint32_t sampleRate = 48000) {
        Configure(sampleRate);
    }

    void Configure(uint32_t sampleRate) {
        sampleRate_ = std::max<uint32_t>(16000, sampleRate);
        lookaheadFrames_ = std::max<size_t>(16, (static_cast<size_t>(sampleRate_) * 6) / 1000); // 6ms
        delayBuf_.assign(lookaheadFrames_ * kOutChannels, 0.0f);
        writePos_ = 0;

        envAttackCoeff_ = 1.0f - std::exp(-1.0f / (0.0010f * static_cast<float>(sampleRate_)));  // 1.0ms
        envReleaseCoeff_ = 1.0f - std::exp(-1.0f / (0.0250f * static_cast<float>(sampleRate_))); // 25ms
        gainAttackCoeff_ = 1.0f - std::exp(-1.0f / (0.0015f * static_cast<float>(sampleRate_))); // 1.5ms (4x inside 6ms)
        hpfMixStep_ = 1.0f / std::max(1.0f, 0.015f * static_cast<float>(sampleRate_));           // 15ms HPF toggle slew

        // 2nd-order Butterworth 90Hz HPF (strips AC/PC fan hum, desk thumps, breath rumble)
        const double fc = 90.0;
        const double w0 = 2.0 * 3.14159265358979323846 * fc / static_cast<double>(sampleRate_);
        const double cosW0 = std::cos(w0);
        const double sinW0 = std::sin(w0);
        const double alpha = sinW0 / std::sqrt(2.0);
        const double a0 = 1.0 + alpha;
        hpfB0_ = static_cast<float>(((1.0 + cosW0) * 0.5) / a0);
        hpfB1_ = static_cast<float>((-(1.0 + cosW0)) / a0);
        hpfB2_ = static_cast<float>(((1.0 + cosW0) * 0.5) / a0);
        hpfA1_ = static_cast<float>((-2.0 * cosW0) / a0);
        hpfA2_ = static_cast<float>((1.0 - alpha) / a0);
        hpfZ1L_ = hpfZ2L_ = hpfZ1R_ = hpfZ2R_ = 0.0f;
        hpfMix_ = 0.0f;

        // 1-pole speech-band sidechain detector (180Hz HPF + 4.2kHz LPF)
        scHpCoeff_ = std::exp(-2.0f * 3.14159265f * 180.0f / static_cast<float>(sampleRate_));
        scLpCoeff_ = 1.0f - std::exp(-2.0f * 3.14159265f * 4200.0f / static_cast<float>(sampleRate_));
        scHpX_ = scHpY_ = scLp_ = 0.0f;

        // Closed-gate hiss dampener (3.2kHz 1-pole LPF)
        darkLpCoeff_ = 1.0f - std::exp(-2.0f * 3.14159265f * 3200.0f / static_cast<float>(sampleRate_));
        darkL_ = darkR_ = 0.0f;

        cachedStrength_ = -1.0f;
        UpdateStrengthParams(0.55f);

        env_ = 0.0f;
        gain_ = 1.0f;
        gateOpen_ = false;
        holdRemaining_ = 0;
    }

    size_t LookaheadFrames() const { return lookaheadFrames_; }
    float CurrentGain() const { return gain_; }
    float OpenThreshold() const { return lastOpenThresh_; }
    bool IsVoiceOpen() const { return gain_ > 0.35f; }

    void ProcessSample(float inL, float inR, bool enabled, float& outL, float& outR) {
        ProcessSample(inL, inR, enabled, 0.55f, outL, outR);
    }

    void ProcessSample(float inL, float inR, bool enabled, float strength, float& outL, float& outR) {
        float s = std::max(0.0f, std::min(1.0f, std::isfinite(strength) ? strength : 0.55f));
        if (std::fabs(s - cachedStrength_) > 0.001f) {
            UpdateStrengthParams(s);
        }

        // Read delayed sample (6ms behind detector)
        size_t idx = writePos_ * kOutChannels;
        float delayedL = delayBuf_[idx];
        float delayedR = delayBuf_[idx + 1];

        // Write undelayed (future) sample into delay ring — always kept warm so toggling never clicks
        delayBuf_[idx] = std::isfinite(inL) ? inL : 0.0f;
        delayBuf_[idx + 1] = std::isfinite(inR) ? inR : 0.0f;
        writePos_ = (writePos_ + 1) % lookaheadFrames_;

        // 90Hz Butterworth HPF always runs to stay state-warm; crossfade smoothly over 15ms on toggle
        float hpfL = hpfB0_ * delayedL + hpfZ1L_;
        hpfZ1L_ = hpfB1_ * delayedL - hpfA1_ * hpfL + hpfZ2L_;
        hpfZ2L_ = hpfB2_ * delayedL - hpfA2_ * hpfL;
        if (!std::isfinite(hpfL)) { hpfZ1L_ = hpfZ2L_ = 0.0f; hpfL = 0.0f; }
        else { if (std::fabs(hpfZ1L_) < 1e-20f) hpfZ1L_ = 0.0f; if (std::fabs(hpfZ2L_) < 1e-20f) hpfZ2L_ = 0.0f; }

        float hpfR = hpfB0_ * delayedR + hpfZ1R_;
        hpfZ1R_ = hpfB1_ * delayedR - hpfA1_ * hpfR + hpfZ2R_;
        hpfZ2R_ = hpfB2_ * delayedR - hpfA2_ * hpfR;
        if (!std::isfinite(hpfR)) { hpfZ1R_ = hpfZ2R_ = 0.0f; hpfR = 0.0f; }
        else { if (std::fabs(hpfZ1R_) < 1e-20f) hpfZ1R_ = 0.0f; if (std::fabs(hpfZ2R_) < 1e-20f) hpfZ2R_ = 0.0f; }

        if (enabled) hpfMix_ = std::min(1.0f, hpfMix_ + hpfMixStep_);
        else hpfMix_ = std::max(0.0f, hpfMix_ - hpfMixStep_);

        float voiceL = delayedL + (hpfL - delayedL) * hpfMix_;
        float voiceR = delayedR + (hpfR - delayedR) * hpfMix_;

        // Speech-band sidechain detector (180Hz-4.2kHz) using dominant channel for mono/dual-mono USB mics
        float scIn = (std::fabs(inL) >= std::fabs(inR)) ? inL : inR;
        if (!std::isfinite(scIn)) scIn = 0.0f;
        float scHp = scHpCoeff_ * (scHpY_ + scIn - scHpX_);
        scHpX_ = scIn;
        scHpY_ = (!std::isfinite(scHp) || std::fabs(scHp) < 1e-20f) ? 0.0f : scHp;
        scLp_ += (scHpY_ - scLp_) * scLpCoeff_;
        if (!std::isfinite(scLp_) || std::fabs(scLp_) < 1e-20f) scLp_ = 0.0f;

        float absDet = std::fabs(scLp_);
        float envCoeff = (absDet > env_) ? envAttackCoeff_ : envReleaseCoeff_;
        env_ += (absDet - env_) * envCoeff;

        float targetGain = 1.0f;
        if (enabled) {
            if (env_ >= lastOpenThresh_) {
                gateOpen_ = true;
                holdRemaining_ = holdSamples_;
                targetGain = 1.0f;
            } else if (env_ >= closeThresh_) {
                if (gateOpen_) {
                    holdRemaining_ = holdSamples_;
                    targetGain = 1.0f;
                } else {
                    float t = (env_ - closeThresh_) / std::max(1e-6f, lastOpenThresh_ - closeThresh_);
                    targetGain = floorGain_ + (1.0f - floorGain_) * (t * t);
                }
            } else {
                if (gateOpen_ && holdRemaining_ > 0) {
                    --holdRemaining_;
                    targetGain = 1.0f;
                } else {
                    gateOpen_ = false;
                    targetGain = floorGain_;
                }
            }
        } else {
            gateOpen_ = true;
            holdRemaining_ = 0;
            targetGain = 1.0f;
        }

        float gCoeff = (targetGain > gain_) ? gainAttackCoeff_ : gainReleaseCoeff_;
        gain_ += (targetGain - gain_) * gCoeff;

        // Smooth closed-gate hiss dampener (3.2kHz LPF blended in as gate closes below 0.85)
        darkL_ += (voiceL - darkL_) * darkLpCoeff_;
        darkR_ += (voiceR - darkR_) * darkLpCoeff_;
        if (!std::isfinite(darkL_) || std::fabs(darkL_) < 1e-20f) darkL_ = 0.0f;
        if (!std::isfinite(darkR_) || std::fabs(darkR_) < 1e-20f) darkR_ = 0.0f;

        if (enabled && gain_ < 0.85f) {
            float brightMix = std::max(0.0f, std::min(1.0f, gain_ / 0.85f));
            voiceL = darkL_ + (voiceL - darkL_) * brightMix;
            voiceR = darkR_ + (voiceR - darkR_) * brightMix;
        }

        outL = voiceL * gain_;
        outR = voiceR * gain_;
    }

private:
    void UpdateStrengthParams(float s) {
        cachedStrength_ = s;
        float openDb = -44.0f + s * 22.0f;          // -44 dBFS (0%) -> -31.9 dBFS (55%) -> -22 dBFS (100%)
        lastOpenThresh_ = std::pow(10.0f, openDb / 20.0f);
        closeThresh_ = lastOpenThresh_ * 0.4217f;   // -7.5 dB hysteresis
        float floorDb = -18.0f - s * 32.0f;         // -18 dB (0%) -> -35.6 dB (55%) -> -50 dB (100%)
        floorGain_ = std::pow(10.0f, floorDb / 20.0f);
        holdSamples_ = static_cast<size_t>(static_cast<double>(sampleRate_) * (0.340 - 0.140 * s));
        float relSec = 0.280f - 0.110f * s;
        gainReleaseCoeff_ = 1.0f - std::exp(-1.0f / (relSec * static_cast<float>(sampleRate_)));
    }

    uint32_t sampleRate_ = 48000;
    size_t lookaheadFrames_ = 288;
    std::vector<float> delayBuf_;
    size_t writePos_ = 0;

    float envAttackCoeff_ = 0.02f;
    float envReleaseCoeff_ = 0.001f;
    float gainAttackCoeff_ = 0.014f;
    float gainReleaseCoeff_ = 0.0001f;
    size_t holdSamples_ = 15360;

    float hpfB0_ = 1.0f, hpfB1_ = 0.0f, hpfB2_ = 0.0f, hpfA1_ = 0.0f, hpfA2_ = 0.0f;
    float hpfZ1L_ = 0.0f, hpfZ2L_ = 0.0f, hpfZ1R_ = 0.0f, hpfZ2R_ = 0.0f;
    float hpfMix_ = 0.0f;
    float hpfMixStep_ = 0.0014f;

    float scHpCoeff_ = 0.976f;
    float scLpCoeff_ = 0.423f;
    float scHpX_ = 0.0f, scHpY_ = 0.0f, scLp_ = 0.0f;

    float darkLpCoeff_ = 0.342f;
    float darkL_ = 0.0f, darkR_ = 0.0f;

    float cachedStrength_ = -1.0f;
    float lastOpenThresh_ = 0.0254f;
    float closeThresh_ = 0.0107f;
    float floorGain_ = 0.0166f;

    float env_ = 0.0f;
    float gain_ = 1.0f;
    bool gateOpen_ = false;
    size_t holdRemaining_ = 0;
};

// Click-free pause/resume & track-switch envelope for deck playback
// (25ms quadratic fade-in only when decoded audio is present, 12ms fade-out on pause,
//  and 4ms exponential micro-decay across MP3 open/seek gaps and generation switches).
struct DeckPauseEnvelope {
    float env = 0.0f;
    float fadeInStep = 0.00083f;
    float fastInStep = 0.00417f;
    float fadeOutStep = 0.00174f;
    float prevL = 0.0f;
    float prevR = 0.0f;
    float decayL = 0.0f;
    float decayR = 0.0f;
    float decayCoeff = 0.9948f;
    bool inGenDecay = false;
    bool fastStart = false;
    uint64_t lastGen = 0;

    explicit DeckPauseEnvelope(uint32_t sampleRate = 48000) {
        Configure(sampleRate);
    }

    void Configure(uint32_t sampleRate) {
        uint32_t sr = std::max<uint32_t>(16000, sampleRate);
        fadeInStep = 1.0f / std::max(1.0f, 0.300f * static_cast<float>(sr));  // Silky 300ms broadcast resume fade-in
        fastInStep = 1.0f / std::max(1.0f, 0.005f * static_cast<float>(sr));  // 5ms anti-click start for hourly time signals
        fadeOutStep = 1.0f / std::max(1.0f, 0.180f * static_cast<float>(sr)); // Smooth 180ms pause fade-out
        decayCoeff = std::exp(-1.0f / (0.004f * static_cast<float>(sr))); // 4ms micro-decay
        ResetSilent();
        fastStart = false;
        lastGen = 0;
    }

    void ResetSilent() {
        env = 0.0f;
        prevL = 0.0f;
        prevR = 0.0f;
        decayL = 0.0f;
        decayR = 0.0f;
        inGenDecay = false;
    }

    void SyncGeneration(uint64_t curGen, bool instantStart = false) {
        if (curGen != lastGen) {
            env = 0.0f;
            fastStart = instantStart;
            lastGen = curGen;
            decayL = prevL;
            decayR = prevR;
            inGenDecay = (std::fabs(decayL) > 1e-4f || std::fabs(decayR) > 1e-4f);
        }
    }

    bool NeedsPop(bool wantPlaying) const {
        return wantPlaying || env > 0.001f;
    }

    bool NeedsOutput(bool wantPlaying) const {
        return wantPlaying || env > 0.001f || std::fabs(prevL) > 1e-4f || std::fabs(prevR) > 1e-4f;
    }

    void ProcessFrame(bool wantPlaying, bool hasAudio, float& l, float& r) {
        if (wantPlaying && hasAudio) {
            env = std::min(1.0f, env + (fastStart ? fastInStep : fadeInStep));
            float g = fastStart ? env : (env * env); // 5ms linear anti-click for time signal; quadratic ease-in for songs
            float outL = l * g;
            float outR = r * g;
            if (inGenDecay) {
                decayL *= decayCoeff;
                decayR *= decayCoeff;
                if (std::fabs(decayL) < 1e-5f && std::fabs(decayR) < 1e-5f) {
                    decayL = 0.0f;
                    decayR = 0.0f;
                    inGenDecay = false;
                }
                outL += decayL;
                outR += decayR;
            }
            l = outL;
            r = outR;
            prevL = l;
            prevR = r;
        } else if (wantPlaying && !hasAudio) {
            // MP3 open / seek / underrun gap: hold env at 0 and exponentially decay previous sample
            env = 0.0f;
            prevL *= decayCoeff;
            prevR *= decayCoeff;
            if (std::fabs(prevL) < 1e-5f) prevL = 0.0f;
            if (std::fabs(prevR) < 1e-5f) prevR = 0.0f;
            decayL = prevL;
            decayR = prevR;
            inGenDecay = (decayL != 0.0f || decayR != 0.0f);
            l = prevL;
            r = prevR;
        } else {
            env = std::max(0.0f, env - fadeOutStep);
            if (hasAudio) {
                float g = env * env;
                float outL = l * g;
                float outR = r * g;
                if (inGenDecay) {
                    decayL *= decayCoeff;
                    decayR *= decayCoeff;
                    if (std::fabs(decayL) < 1e-5f && std::fabs(decayR) < 1e-5f) {
                        decayL = 0.0f;
                        decayR = 0.0f;
                        inGenDecay = false;
                    }
                    outL += decayL;
                    outR += decayR;
                }
                l = outL;
                r = outR;
                prevL = l;
                prevR = r;
            } else {
                prevL *= decayCoeff;
                prevR *= decayCoeff;
                if (std::fabs(prevL) < 1e-5f) prevL = 0.0f;
                if (std::fabs(prevR) < 1e-5f) prevR = 0.0f;
                decayL = prevL;
                decayR = prevR;
                inGenDecay = (decayL != 0.0f || decayR != 0.0f);
                l = prevL;
                r = prevR;
            }
        }
    }

    float NextGain(bool wantPlaying, bool hasAudio = true) {
        if (wantPlaying && hasAudio) {
            env = std::min(1.0f, env + fadeInStep);
        } else if (wantPlaying && !hasAudio) {
            env = 0.0f;
        } else {
            env = std::max(0.0f, env - fadeOutStep);
        }
        return env * env;
    }
};

// Continuous voice-ducking processor that tracks speech across ALL mix modes (0, 1, 2)
// so switching MicOnly -> MicAndMusic while speaking NEVER produces a volume spike.
class VoiceDuckingProcessor {
public:
    explicit VoiceDuckingProcessor(uint32_t sampleRate = 48000) {
        Configure(sampleRate);
    }

    void Configure(uint32_t sampleRate) {
        sampleRate_ = std::max<uint32_t>(16000, sampleRate);
        duckAttackCoeff_ = 1.0f - std::exp(-1.0f / (0.025f * static_cast<float>(sampleRate_))); // 25ms fast attack
        duckFadeStep_ = 1.0f / std::max(1.0f, 2.5f * static_cast<float>(sampleRate_));
        voiceFadePos_ = 1.0f;
        activeFadePos_ = 1.0f;
        curDuckGain_ = 1.0f;
        holdRemaining_ = 0;
        voiceConfirmSamples_ = 0;
        voiceTriggered_ = false;
        mode_ = 1;
        duckEnabledGlobal_ = true;
        duckAmount_ = 0.55f;
    }

    void BeginBlock(int mode, bool duckEnabledGlobal, float duckAmount, float duckThresh,
                    int holdMs, int releaseMs, float micRms, float configuredMicGain,
                    bool gateOpenOrBypass, uint32_t framesToWrite) {
        mode_ = mode;
        duckEnabledGlobal_ = duckEnabledGlobal;
        duckAmount_ = std::max(0.0f, std::min(1.0f, duckAmount));
        duckFadeStep_ = 1.0f / std::max(1.0f, (static_cast<float>(std::max(100, releaseMs)) / 1000.0f) * static_cast<float>(sampleRate_));
        const size_t duckHoldSamples = static_cast<size_t>((static_cast<double>(sampleRate_) * static_cast<double>(std::max(0, holdMs))) / 1000.0);
        const size_t confirmTargetSamples = static_cast<size_t>((static_cast<double>(sampleRate_) * 40.0) / 1000.0); // 40ms transient guard (rejects keyboard clacks)

        bool micGainOff = (configuredMicGain <= 0.001f);
        float micDetectRms = micGainOff ? 0.0f : (micRms * std::max(0.5f, configuredMicGain));
        bool alreadyDucking = (holdRemaining_ > 0) || (voiceFadePos_ < 0.96f);
        float effectiveThresh = alreadyDucking ? (duckThresh * 0.45f) : duckThresh;
        bool micActive = !micGainOff && gateOpenOrBypass && (micDetectRms > effectiveThresh);

        if (micGainOff) {
            voiceConfirmSamples_ = 0;
            holdRemaining_ = 0;
            voiceTriggered_ = false;
        } else if (duckEnabledGlobal_ && micActive) {
            if (alreadyDucking) {
                holdRemaining_ = duckHoldSamples;
                voiceTriggered_ = true;
                voiceConfirmSamples_ = 0;
            } else {
                voiceConfirmSamples_ += framesToWrite;
                if (voiceConfirmSamples_ >= confirmTargetSamples) {
                    holdRemaining_ = duckHoldSamples;
                    voiceTriggered_ = true;
                } else {
                    voiceTriggered_ = false;
                }
            }
        } else {
            voiceConfirmSamples_ = 0;
            if (duckEnabledGlobal_ && holdRemaining_ > 0) {
                holdRemaining_ = (holdRemaining_ > framesToWrite) ? (holdRemaining_ - framesToWrite) : 0;
                voiceTriggered_ = true;
            } else {
                holdRemaining_ = 0;
                voiceTriggered_ = false;
            }
        }
    }

    float NextSampleGain() {
        if (duckEnabledGlobal_ && voiceTriggered_) {
            voiceFadePos_ += (0.0f - voiceFadePos_) * duckAttackCoeff_;
        } else {
            voiceFadePos_ = std::min(1.0f, voiceFadePos_ + duckFadeStep_);
        }

        // In MicOnly (0) & MicAndMusic (1), music ducking tracks voiceFadePos_ directly so 0->1 has 0.0 dB spike.
        // In MusicOnly (2), activeFadePos_ gently glides toward 1.0 while voiceFadePos_ stays warm in the background.
        float targetFadePos = (mode_ == 2) ? 1.0f : voiceFadePos_;
        if (targetFadePos < activeFadePos_) {
            activeFadePos_ += (targetFadePos - activeFadePos_) * duckAttackCoeff_;
        } else {
            activeFadePos_ = std::min(targetFadePos, activeFadePos_ + duckFadeStep_);
        }

        float curvedFade = activeFadePos_ * activeFadePos_;
        curDuckGain_ = (1.0f - duckAmount_) + duckAmount_ * curvedFade;
        return curDuckGain_;
    }

    float CurrentGain() const { return curDuckGain_; }
    bool IsDuckingActive() const { return (mode_ == 1) && voiceTriggered_ && (curDuckGain_ < 0.98f); }
    bool ShouldAutoPauseDeck() const {
        // Only auto-pause when ducking depth is dialed all the way to 100% (>= 99.5%)
        // AND the smooth fade-down has already reached near-silence (<= 0.004, <-48dB).
        return (mode_ == 1) && duckEnabledGlobal_ && (duckAmount_ >= 0.995f) &&
               voiceTriggered_ && (curDuckGain_ <= 0.004f);
    }

private:
    uint32_t sampleRate_ = 48000;
    float duckAttackCoeff_ = 0.00083f;
    float duckFadeStep_ = 0.000008f;
    float voiceFadePos_ = 1.0f;
    float activeFadePos_ = 1.0f;
    float curDuckGain_ = 1.0f;
    size_t holdRemaining_ = 0;
    size_t voiceConfirmSamples_ = 0;
    bool voiceTriggered_ = false;
    int mode_ = 1;
    bool duckEnabledGlobal_ = true;
    float duckAmount_ = 0.55f;
};

// Real-time studio microphone voice effects processor.
// Presets: 0=原声, 1=唱歌混响, 2=KTV回音, 3=磁性电台, 4=喊麦大厅, 5=对讲机
class MicVoiceFxProcessor {
public:
    explicit MicVoiceFxProcessor(uint32_t sampleRate = 48000) {
        ConfigureRate(sampleRate);
    }

    void ConfigureRate(uint32_t sampleRate) {
        sampleRate_ = std::max<uint32_t>(16000, std::min<uint32_t>(192000, sampleRate));
        double scale = static_cast<double>(sampleRate_) / 44100.0;

        static const int kCombTunings[kNumCombs] = { 1116, 1188, 1277, 1356, 1422, 1491, 1557, 1617 };
        static const int kAllpassTunings[kNumAllpass] = { 556, 441, 341, 225 };
        constexpr int kStereoSpread = 23;

        for (int i = 0; i < kNumCombs; ++i) {
            int lenL = std::max(16, static_cast<int>(std::llround(kCombTunings[i] * scale)));
            int lenR = std::max(16, static_cast<int>(std::llround((kCombTunings[i] + kStereoSpread) * scale)));
            combL_[i].Init(lenL);
            combR_[i].Init(lenR);
        }
        for (int i = 0; i < kNumAllpass; ++i) {
            int lenL = std::max(8, static_cast<int>(std::llround(kAllpassTunings[i] * scale)));
            int lenR = std::max(8, static_cast<int>(std::llround((kAllpassTunings[i] + kStereoSpread) * scale)));
            apL_[i].Init(lenL);
            apR_[i].Init(lenR);
        }

        preDelayMax_ = std::max<size_t>(16, (static_cast<size_t>(sampleRate_) * 60) / 1000);
        preDelayL_.assign(preDelayMax_, 0.0f);
        preDelayR_.assign(preDelayMax_, 0.0f);
        preDelayWrite_ = 0;

        echoMax_ = std::max<size_t>(64, (static_cast<size_t>(sampleRate_) * 500) / 1000);
        echoBufL_.assign(echoMax_, 0.0f);
        echoBufR_.assign(echoMax_, 0.0f);
        echoWrite_ = 0;
        echoLpL_ = 0.0f;
        echoLpR_ = 0.0f;

        // 1-pole lowpass damping coeff (~3.2 kHz) for warm analog echo repeats
        echoDampCoeff_ = 1.0f - std::exp(-2.0f * 3.14159265f * 3200.0f / static_cast<float>(sampleRate_));
        compAttackCoeff_ = 1.0f - std::exp(-1.0f / (0.004f * static_cast<float>(sampleRate_)));
        compReleaseCoeff_ = 1.0f - std::exp(-1.0f / (0.120f * static_cast<float>(sampleRate_)));
        xfadeStep_ = 1.0f / std::max(1.0f, 0.015f * static_cast<float>(sampleRate_)); // 15ms smooth switch

        compEnv_ = 0.0f;
        presetMix_ = 1.0f;
        activePreset_ = -1;
        SetPreset(0, 0.55f);
    }

    void ClearTails() {
        for (int i = 0; i < kNumCombs; ++i) { combL_[i].Clear(); combR_[i].Clear(); }
        for (int i = 0; i < kNumAllpass; ++i) { apL_[i].Clear(); apR_[i].Clear(); }
        std::fill(preDelayL_.begin(), preDelayL_.end(), 0.0f);
        std::fill(preDelayR_.begin(), preDelayR_.end(), 0.0f);
        std::fill(echoBufL_.begin(), echoBufL_.end(), 0.0f);
        std::fill(echoBufR_.begin(), echoBufR_.end(), 0.0f);
        echoLpL_ = 0.0f;
        echoLpR_ = 0.0f;
        compEnv_ = 0.0f;
        for (int i = 0; i < kMaxEqStages; ++i) eq_[i].ResetState();
    }

    void ProcessSample(float inL, float inR, int preset, float intensity, float& outL, float& outR) {
        preset = std::max(0, std::min(5, preset));
        intensity = std::max(0.0f, std::min(1.0f, intensity));

        if (preset != activePreset_) {
            SetPreset(preset, intensity);
            presetMix_ = 0.0f;
        } else {
            intensity_ = intensity;
        }

        if (presetMix_ < 1.0f) {
            presetMix_ = std::min(1.0f, presetMix_ + xfadeStep_);
        }

        if (activePreset_ == 0 || intensity_ <= 0.001f) {
            outL = inL;
            outR = inR;
            return;
        }

        float pL = inL;
        float pR = inR;

        // 1. Preset EQ shaping (zero-latency biquad cascade)
        for (int i = 0; i < numEqStages_; ++i) {
            eq_[i].ProcessStereo(pL, pR);
        }

        // 2. Preset-specific character: compression / saturation
        if (activePreset_ == 3) {
            // Broadcast radio warmth + gentle soft-knee vocal compressor
            ApplyCompressor(pL, pR, 0.14f, 3.2f, 1.32f);
        } else if (activePreset_ == 5) {
            // Walkie-talkie gritty warm saturation + tight radio compression
            pL = std::tanh(pL * (1.8f + 1.4f * intensity_)) * 0.72f;
            pR = std::tanh(pR * (1.8f + 1.4f * intensity_)) * 0.72f;
            ApplyCompressor(pL, pR, 0.10f, 5.0f, 1.25f);
        } else if (activePreset_ == 1 || activePreset_ == 2 || activePreset_ == 4) {
            ApplyCompressor(pL, pR, 0.22f, 2.0f, 1.08f);
        }

        float wetL = pL;
        float wetR = pR;

        // 3. Stereo Freeverb tail (Singing / KTV / Radio ambience / Arena MC)
        if (reverbBaseWet_ > 0.001f) {
            float revInL = preDelayL_[preDelayReadIdx_];
            float revInR = preDelayR_[preDelayReadIdx_];
            size_t pw = preDelayWrite_;
            preDelayL_[pw] = pL;
            preDelayR_[pw] = pR;
            preDelayWrite_ = (pw + 1) % preDelayMax_;
            preDelayReadIdx_ = (preDelayWrite_ + preDelayMax_ - preDelaySamples_) % preDelayMax_;

            float monoIn = (revInL + revInR) * 0.015f;
            float sumL = 0.0f, sumR = 0.0f;
            for (int i = 0; i < kNumCombs; ++i) {
                sumL += combL_[i].Process(monoIn, reverbRoom_, reverbDamp_);
                sumR += combR_[i].Process(monoIn, reverbRoom_, reverbDamp_);
            }
            for (int i = 0; i < kNumAllpass; ++i) {
                sumL = apL_[i].Process(sumL);
                sumR = apR_[i].Process(sumR);
            }
            float revWet = reverbBaseWet_ * intensity_;
            wetL += sumL * revWet;
            wetR += sumR * revWet;
        }

        // 4. Warm analog lowpass-damped stereo echo (KTV / Arena MC)
        if (echoBaseWet_ > 0.001f) {
            size_t rL = (echoWrite_ + echoMax_ - echoDelaySamplesL_) % echoMax_;
            size_t rR = (echoWrite_ + echoMax_ - echoDelaySamplesR_) % echoMax_;
            float tapL = echoBufL_[rL];
            float tapR = echoBufR_[rR];

            echoLpL_ += (tapL - echoLpL_) * echoDampCoeff_;
            echoLpR_ += (tapR - echoLpR_) * echoDampCoeff_;
            if (std::fabs(echoLpL_) < 1e-18f) echoLpL_ = 0.0f;
            if (std::fabs(echoLpR_) < 1e-18f) echoLpR_ = 0.0f;

            float fb = echoFeedback_;
            echoBufL_[echoWrite_] = pL + echoLpR_ * fb; // subtle ping-pong width
            echoBufR_[echoWrite_] = pR + echoLpL_ * fb;
            echoWrite_ = (echoWrite_ + 1) % echoMax_;

            float eWet = echoBaseWet_ * intensity_;
            wetL += echoLpL_ * eWet;
            wetR += echoLpR_ * eWet;
        }

        // Blend dry/wet for smooth intensity control & preset crossfade
        if (activePreset_ == 3 || activePreset_ == 5) {
            float dry = 1.0f - intensity_ * 0.85f;
            wetL = inL * dry + wetL * (intensity_ * 0.85f);
            wetR = inR * dry + wetR * (intensity_ * 0.85f);
        }

        outL = inL + (wetL - inL) * presetMix_;
        outR = inR + (wetR - inR) * presetMix_;
        if (!std::isfinite(outL)) outL = inL;
        if (!std::isfinite(outR)) outR = inR;
    }

private:
    static constexpr int kNumCombs = 8;
    static constexpr int kNumAllpass = 4;
    static constexpr int kMaxEqStages = 5;

    struct VoiceBiquad {
        float b0 = 1.0f, b1 = 0.0f, b2 = 0.0f, a1 = 0.0f, a2 = 0.0f;
        float z1L = 0.0f, z2L = 0.0f, z1R = 0.0f, z2R = 0.0f;

        void ResetState() { z1L = z2L = z1R = z2R = 0.0f; }

        void SetHpf(uint32_t sr, double freq, double Q = 0.7071) {
            double w0 = 2.0 * 3.141592653589793 * freq / sr;
            double cs = std::cos(w0), sn = std::sin(w0);
            double alpha = sn / (2.0 * Q);
            double a0 = 1.0 + alpha;
            b0 = static_cast<float>(((1.0 + cs) * 0.5) / a0);
            b1 = static_cast<float>((-(1.0 + cs)) / a0);
            b2 = b0;
            a1 = static_cast<float>((-2.0 * cs) / a0);
            a2 = static_cast<float>((1.0 - alpha) / a0);
            ResetState();
        }

        void SetLpf(uint32_t sr, double freq, double Q = 0.7071) {
            double w0 = 2.0 * 3.141592653589793 * freq / sr;
            double cs = std::cos(w0), sn = std::sin(w0);
            double alpha = sn / (2.0 * Q);
            double a0 = 1.0 + alpha;
            b0 = static_cast<float>(((1.0 - cs) * 0.5) / a0);
            b1 = static_cast<float>((1.0 - cs) / a0);
            b2 = b0;
            a1 = static_cast<float>((-2.0 * cs) / a0);
            a2 = static_cast<float>((1.0 - alpha) / a0);
            ResetState();
        }

        void SetPeak(uint32_t sr, double freq, double gainDb, double Q = 1.0) {
            double A = std::pow(10.0, gainDb / 40.0);
            double w0 = 2.0 * 3.141592653589793 * freq / sr;
            double cs = std::cos(w0), sn = std::sin(w0);
            double alpha = sn / (2.0 * Q);
            double a0 = 1.0 + alpha / A;
            b0 = static_cast<float>((1.0 + alpha * A) / a0);
            b1 = static_cast<float>((-2.0 * cs) / a0);
            b2 = static_cast<float>((1.0 - alpha * A) / a0);
            a1 = b1;
            a2 = static_cast<float>((1.0 - alpha / A) / a0);
            ResetState();
        }

        void SetLowShelf(uint32_t sr, double freq, double gainDb) {
            double A = std::pow(10.0, gainDb / 40.0);
            double w0 = 2.0 * 3.141592653589793 * freq / sr;
            double cs = std::cos(w0), sn = std::sin(w0);
            double twoSqrtAAlpha = 2.0 * std::sqrt(A) * (sn / std::sqrt(2.0));
            double a0 = (A + 1.0) + (A - 1.0) * cs + twoSqrtAAlpha;
            b0 = static_cast<float>((A * ((A + 1.0) - (A - 1.0) * cs + twoSqrtAAlpha)) / a0);
            b1 = static_cast<float>((2.0 * A * ((A - 1.0) - (A + 1.0) * cs)) / a0);
            b2 = static_cast<float>((A * ((A + 1.0) - (A - 1.0) * cs - twoSqrtAAlpha)) / a0);
            a1 = static_cast<float>((-2.0 * ((A - 1.0) + (A + 1.0) * cs)) / a0);
            a2 = static_cast<float>(((A + 1.0) + (A - 1.0) * cs - twoSqrtAAlpha) / a0);
            ResetState();
        }

        void SetHighShelf(uint32_t sr, double freq, double gainDb) {
            double A = std::pow(10.0, gainDb / 40.0);
            double w0 = 2.0 * 3.141592653589793 * freq / sr;
            double cs = std::cos(w0), sn = std::sin(w0);
            double twoSqrtAAlpha = 2.0 * std::sqrt(A) * (sn / std::sqrt(2.0));
            double a0 = (A + 1.0) - (A - 1.0) * cs + twoSqrtAAlpha;
            b0 = static_cast<float>((A * ((A + 1.0) + (A - 1.0) * cs + twoSqrtAAlpha)) / a0);
            b1 = static_cast<float>((-2.0 * A * ((A - 1.0) + (A + 1.0) * cs)) / a0);
            b2 = static_cast<float>((A * ((A + 1.0) + (A - 1.0) * cs - twoSqrtAAlpha)) / a0);
            a1 = static_cast<float>((2.0 * ((A - 1.0) - (A + 1.0) * cs)) / a0);
            a2 = static_cast<float>(((A + 1.0) - (A - 1.0) * cs - twoSqrtAAlpha) / a0);
            ResetState();
        }

        void ProcessStereo(float& l, float& r) {
            float outL = b0 * l + z1L;
            z1L = b1 * l - a1 * outL + z2L;
            z2L = b2 * l - a2 * outL;
            if (std::fabs(z1L) < 1e-18f) z1L = 0.0f;
            if (std::fabs(z2L) < 1e-18f) z2L = 0.0f;
            l = outL;

            float outR = b0 * r + z1R;
            z1R = b1 * r - a1 * outR + z2R;
            z2R = b2 * r - a2 * outR;
            if (std::fabs(z1R) < 1e-18f) z1R = 0.0f;
            if (std::fabs(z2R) < 1e-18f) z2R = 0.0f;
            r = outR;
        }
    };

    struct CombFilter {
        std::vector<float> buf;
        size_t idx = 0;
        float filterStore = 0.0f;

        void Init(int len) { buf.assign(std::max(1, len), 0.0f); idx = 0; filterStore = 0.0f; }
        void Clear() { std::fill(buf.begin(), buf.end(), 0.0f); idx = 0; filterStore = 0.0f; }
        float Process(float input, float feedback, float damp) {
            float out = buf[idx];
            filterStore = out * (1.0f - damp) + filterStore * damp;
            if (std::fabs(filterStore) < 1e-18f) filterStore = 0.0f;
            buf[idx] = input + filterStore * feedback;
            if (++idx >= buf.size()) idx = 0;
            return out;
        }
    };

    struct AllpassFilter {
        std::vector<float> buf;
        size_t idx = 0;

        void Init(int len) { buf.assign(std::max(1, len), 0.0f); idx = 0; }
        void Clear() { std::fill(buf.begin(), buf.end(), 0.0f); idx = 0; }
        float Process(float input) {
            float bufOut = buf[idx];
            float out = -input + bufOut;
            buf[idx] = input + bufOut * 0.5f;
            if (std::fabs(buf[idx]) < 1e-18f) buf[idx] = 0.0f;
            if (++idx >= buf.size()) idx = 0;
            return out;
        }
    };

    void ApplyCompressor(float& l, float& r, float thresh, float ratio, float makeup) {
        float peak = std::max(std::fabs(l), std::fabs(r));
        float coeff = (peak > compEnv_) ? compAttackCoeff_ : compReleaseCoeff_;
        compEnv_ += (peak - compEnv_) * coeff;
        float gain = 1.0f;
        if (compEnv_ > thresh && compEnv_ > 1e-6f) {
            float target = thresh + (compEnv_ - thresh) / ratio;
            gain = target / compEnv_;
        }
        float total = gain * makeup;
        l *= total;
        r *= total;
    }

    void SetPreset(int preset, float intensity) {
        activePreset_ = preset;
        intensity_ = intensity;
        ClearTails();
        numEqStages_ = 0;
        reverbBaseWet_ = 0.0f;
        reverbRoom_ = 0.72f;
        reverbDamp_ = 0.40f;
        preDelaySamples_ = std::max<size_t>(1, (static_cast<size_t>(sampleRate_) * 20) / 1000);
        echoBaseWet_ = 0.0f;
        echoFeedback_ = 0.0f;
        echoDelaySamplesL_ = std::max<size_t>(1, (static_cast<size_t>(sampleRate_) * 210) / 1000);
        echoDelaySamplesR_ = std::max<size_t>(1, (static_cast<size_t>(sampleRate_) * 245) / 1000);

        switch (preset) {
            case 1: // 唱歌混响 (Singing Lush Reverb)
                eq_[0].SetHpf(sampleRate_, 80.0);
                eq_[1].SetPeak(sampleRate_, 180.0, 1.8, 0.9);
                eq_[2].SetPeak(sampleRate_, 3200.0, 2.2, 1.1);
                eq_[3].SetHighShelf(sampleRate_, 9000.0, 2.0);
                numEqStages_ = 4;
                preDelaySamples_ = std::max<size_t>(1, (static_cast<size_t>(sampleRate_) * 22) / 1000);
                reverbRoom_ = 0.78f;
                reverbDamp_ = 0.38f;
                reverbBaseWet_ = 1.65f;
                break;

            case 2: // KTV回音 (KTV Reverb + Warm Filtered Stereo Echo)
                eq_[0].SetHpf(sampleRate_, 80.0);
                eq_[1].SetPeak(sampleRate_, 180.0, 1.5, 0.9);
                eq_[2].SetPeak(sampleRate_, 3200.0, 2.5, 1.1);
                eq_[3].SetHighShelf(sampleRate_, 9000.0, 1.8);
                numEqStages_ = 4;
                preDelaySamples_ = std::max<size_t>(1, (static_cast<size_t>(sampleRate_) * 18) / 1000);
                reverbRoom_ = 0.72f;
                reverbDamp_ = 0.42f;
                reverbBaseWet_ = 1.15f;
                echoDelaySamplesL_ = std::max<size_t>(1, (static_cast<size_t>(sampleRate_) * 210) / 1000);
                echoDelaySamplesR_ = std::max<size_t>(1, (static_cast<size_t>(sampleRate_) * 245) / 1000);
                echoFeedback_ = 0.36f;
                echoBaseWet_ = 0.42f;
                break;

            case 3: // 磁性电台 (Magnetic Radio Host)
                eq_[0].SetHpf(sampleRate_, 65.0);
                eq_[1].SetLowShelf(sampleRate_, 130.0, 4.2);
                eq_[2].SetPeak(sampleRate_, 420.0, -2.2, 1.2);
                eq_[3].SetPeak(sampleRate_, 3200.0, 3.2, 1.0);
                eq_[4].SetHighShelf(sampleRate_, 9000.0, 1.8);
                numEqStages_ = 5;
                preDelaySamples_ = std::max<size_t>(1, (static_cast<size_t>(sampleRate_) * 12) / 1000);
                reverbRoom_ = 0.48f;
                reverbDamp_ = 0.55f;
                reverbBaseWet_ = 0.30f;
                break;

            case 4: // 喊麦大厅 (Arena MC Hall + Big Echo)
                eq_[0].SetHpf(sampleRate_, 90.0);
                eq_[1].SetPeak(sampleRate_, 2500.0, 3.0, 1.0);
                eq_[2].SetHighShelf(sampleRate_, 8000.0, 1.5);
                numEqStages_ = 3;
                preDelaySamples_ = std::max<size_t>(1, (static_cast<size_t>(sampleRate_) * 28) / 1000);
                reverbRoom_ = 0.86f;
                reverbDamp_ = 0.32f;
                reverbBaseWet_ = 2.00f;
                echoDelaySamplesL_ = std::max<size_t>(1, (static_cast<size_t>(sampleRate_) * 300) / 1000);
                echoDelaySamplesR_ = std::max<size_t>(1, (static_cast<size_t>(sampleRate_) * 340) / 1000);
                echoFeedback_ = 0.42f;
                echoBaseWet_ = 0.50f;
                break;

            case 5: // 对讲机 (Walkie-Talkie Bandpass + Grit)
                eq_[0].SetHpf(sampleRate_, 380.0);
                eq_[1].SetHpf(sampleRate_, 380.0);
                eq_[2].SetLpf(sampleRate_, 2900.0);
                eq_[3].SetLpf(sampleRate_, 2900.0);
                numEqStages_ = 4;
                break;

            default: // 0: 原声
                break;
        }
        preDelayReadIdx_ = (preDelayWrite_ + preDelayMax_ - preDelaySamples_) % preDelayMax_;
    }

    uint32_t sampleRate_ = 48000;
    int activePreset_ = -1;
    float intensity_ = 0.55f;
    float presetMix_ = 1.0f;
    float xfadeStep_ = 0.0014f;

    VoiceBiquad eq_[kMaxEqStages];
    int numEqStages_ = 0;

    CombFilter combL_[kNumCombs];
    CombFilter combR_[kNumCombs];
    AllpassFilter apL_[kNumAllpass];
    AllpassFilter apR_[kNumAllpass];

    std::vector<float> preDelayL_;
    std::vector<float> preDelayR_;
    size_t preDelayMax_ = 2880;
    size_t preDelaySamples_ = 960;
    size_t preDelayWrite_ = 0;
    size_t preDelayReadIdx_ = 0;
    float reverbRoom_ = 0.72f;
    float reverbDamp_ = 0.40f;
    float reverbBaseWet_ = 0.0f;

    std::vector<float> echoBufL_;
    std::vector<float> echoBufR_;
    size_t echoMax_ = 24000;
    size_t echoDelaySamplesL_ = 10080;
    size_t echoDelaySamplesR_ = 11760;
    size_t echoWrite_ = 0;
    float echoLpL_ = 0.0f;
    float echoLpR_ = 0.0f;
    float echoDampCoeff_ = 0.34f;
    float echoFeedback_ = 0.0f;
    float echoBaseWet_ = 0.0f;

    float compAttackCoeff_ = 0.005f;
    float compReleaseCoeff_ = 0.0002f;
    float compEnv_ = 0.0f;
};

// Single-voice toggle SFX overlay bus (zero stacking; 15ms click-free fade-out tail slot on stop/switch)
class SfxOverlayEngine {
public:
    static constexpr size_t kMaxSfxSeconds = 30;

    struct CachedClip {
        std::shared_ptr<const std::vector<float>> pcm; // Interleaved stereo float at sampleRate
        uint64_t fileSize = 0;
        uint64_t lastWriteTime = 0;
    };

    struct Voice {
        int tagId = -1;
        std::shared_ptr<const std::vector<float>> pcm;
        size_t framePos = 0;
        float gain = 1.0f;
        bool stopping = false;
        float stopGain = 1.0f;
    };

    // Returns: 1 = started playing, 2 = toggled OFF (same tagId stopped), 0 = error
    int PlayFile(int tagId, const wchar_t* filePath, float gain, uint32_t sampleRate, wchar_t* errBuf, int errBufChars) {
        {
            std::lock_guard<std::mutex> lock(voiceMutex_);
            if (activeVoice_.pcm && !activeVoice_.stopping && activeVoice_.tagId == tagId) {
                activeVoice_.stopping = true;
                return 2; // Toggle OFF — clicking the same sound again stops it instead of stacking copies!
            }
        }

        if (!filePath || !*filePath) {
            CopyWide(errBuf, errBufChars, L"音效文件路径为空");
            return 0;
        }
        WIN32_FILE_ATTRIBUTE_DATA fad{};
        if (!GetFileAttributesExW(filePath, GetFileExInfoStandard, &fad) || (fad.dwFileAttributes & FILE_ATTRIBUTE_DIRECTORY) != 0) {
            CopyWide(errBuf, errBufChars, L"找不到指定的音效文件");
            return 0;
        }
        uint64_t fSize = (static_cast<uint64_t>(fad.nFileSizeHigh) << 32) | fad.nFileSizeLow;
        uint64_t fTime = (static_cast<uint64_t>(fad.ftLastWriteTime.dwHighDateTime) << 32) | fad.ftLastWriteTime.dwLowDateTime;
        std::wstring key = std::wstring(filePath) + L"|" + std::to_wstring(sampleRate);

        std::shared_ptr<const std::vector<float>> clip;
        {
            std::lock_guard<std::mutex> lock(cacheMutex_);
            auto it = fileCache_.find(key);
            if (it != fileCache_.end() && it->second.fileSize == fSize && it->second.lastWriteTime == fTime && it->second.pcm) {
                clip = it->second.pcm;
            }
        }
        if (!clip) {
            std::vector<float> decoded;
            if (!DecodeAudioFileToStereoFloat(filePath, sampleRate, kMaxSfxSeconds, decoded)) {
                CopyWide(errBuf, errBufChars, L"解码音效文件失败");
                return 0;
            }
            if (decoded.empty()) {
                CopyWide(errBuf, errBufChars, L"音效文件无有效音频内容");
                return 0;
            }
            clip = std::make_shared<std::vector<float>>(std::move(decoded));
            std::lock_guard<std::mutex> lock(cacheMutex_);
            if (fileCache_.size() >= 8) fileCache_.clear();
            fileCache_[key] = CachedClip{ clip, fSize, fTime };
        }

        float safeGain = std::isfinite(gain) ? std::max(0.0f, std::min(1.5f, gain)) : 0.78f;
        std::lock_guard<std::mutex> lock(voiceMutex_);
        if (activeVoice_.pcm && !activeVoice_.stopping && activeVoice_.tagId == tagId) {
            activeVoice_.stopping = true;
            return 2;
        }
        if (activeVoice_.pcm) {
            fadingOutVoice_ = activeVoice_;
            fadingOutVoice_.stopping = true;
        }
        activeVoice_.tagId = tagId;
        activeVoice_.pcm = std::move(clip);
        activeVoice_.framePos = 0;
        activeVoice_.gain = safeGain;
        activeVoice_.stopping = false;
        activeVoice_.stopGain = 1.0f;
        return 1;
    }

    int GetActiveTag() {
        std::lock_guard<std::mutex> lock(voiceMutex_);
        if (activeVoice_.pcm && !activeVoice_.stopping) return activeVoice_.tagId;
        return -1;
    }

    void StopAll() {
        std::lock_guard<std::mutex> lock(voiceMutex_);
        if (activeVoice_.pcm) activeVoice_.stopping = true;
        if (fadingOutVoice_.pcm) fadingOutVoice_.stopping = true;
    }

    void ResetImmediate() {
        std::lock_guard<std::mutex> lock(voiceMutex_);
        activeVoice_ = Voice{};
        fadingOutVoice_ = Voice{};
    }

    bool RenderBlock(float* outStereo, size_t frames, uint32_t sampleRate) {
        std::fill(outStereo, outStereo + frames * 2, 0.0f);
        std::lock_guard<std::mutex> lock(voiceMutex_);
        const float stopStep = 1.0f / std::max(1.0f, 0.015f * static_cast<float>(sampleRate));
        bool a = RenderVoice(activeVoice_, outStereo, frames, stopStep);
        bool b = RenderVoice(fadingOutVoice_, outStereo, frames, stopStep);
        return a || b;
    }

private:
    static bool RenderVoice(Voice& vc, float* outStereo, size_t frames, float stopStep) {
        if (!vc.pcm) return false;
        const float* src = vc.pcm->data();
        size_t totalFrames = vc.pcm->size() / 2;
        if (vc.framePos >= totalFrames) {
            vc = Voice{};
            return false;
        }
        size_t n = std::min(frames, totalFrames - vc.framePos);
        float g = vc.gain;
        for (size_t i = 0; i < n; ++i) {
            float sg = vc.stopping ? vc.stopGain : 1.0f;
            if (vc.stopping) {
                vc.stopGain = std::max(0.0f, vc.stopGain - stopStep);
                if (vc.stopGain <= 0.0001f) {
                    vc = Voice{};
                    return true;
                }
            }
            size_t si = (vc.framePos + i) * 2;
            outStereo[i * 2] += src[si] * g * sg;
            outStereo[i * 2 + 1] += src[si + 1] * g * sg;
        }
        vc.framePos += n;
        if (vc.framePos >= totalFrames) vc = Voice{};
        return true;
    }

    static bool DecodeAudioFileToStereoFloat(const wchar_t* filePath, uint32_t targetRate, size_t maxSeconds, std::vector<float>& outStereo) {
        outStereo.clear();
        ScopedCom com(COINIT_MULTITHREADED);
        HRESULT hrMf = MFStartup(MF_VERSION, MFSTARTUP_NOSOCKET);
        if (FAILED(hrMf)) return false;

        bool ok = false;
        ComPtr<IMFSourceReader> reader;
        HRESULT hr = MFCreateSourceReaderFromURL(filePath, nullptr, &reader);
        if (SUCCEEDED(hr) && reader) {
            reader->SetStreamSelection(static_cast<DWORD>(MF_SOURCE_READER_ALL_STREAMS), FALSE);
            hr = reader->SetStreamSelection(static_cast<DWORD>(MF_SOURCE_READER_FIRST_AUDIO_STREAM), TRUE);
            bool usePcm16 = false;
            if (SUCCEEDED(hr)) {
                ComPtr<IMFMediaType> partial;
                if (SUCCEEDED(MFCreateMediaType(&partial))) {
                    partial->SetGUID(MF_MT_MAJOR_TYPE, MFMediaType_Audio);
                    partial->SetGUID(MF_MT_SUBTYPE, MFAudioFormat_Float);
                    hr = reader->SetCurrentMediaType(static_cast<DWORD>(MF_SOURCE_READER_FIRST_AUDIO_STREAM), nullptr, partial.Get());
                    if (FAILED(hr)) {
                        partial->SetGUID(MF_MT_SUBTYPE, MFAudioFormat_PCM);
                        partial->SetUINT32(MF_MT_AUDIO_BITS_PER_SAMPLE, 16);
                        hr = reader->SetCurrentMediaType(static_cast<DWORD>(MF_SOURCE_READER_FIRST_AUDIO_STREAM), nullptr, partial.Get());
                        if (SUCCEEDED(hr)) usePcm16 = true;
                    }
                }
            }
            if (SUCCEEDED(hr)) {
                uint32_t srcRate = targetRate, srcCh = 2;
                ComPtr<IMFMediaType> actual;
                if (SUCCEEDED(reader->GetCurrentMediaType(static_cast<DWORD>(MF_SOURCE_READER_FIRST_AUDIO_STREAM), &actual)) && actual) {
                    actual->GetUINT32(MF_MT_AUDIO_SAMPLES_PER_SECOND, &srcRate);
                    actual->GetUINT32(MF_MT_AUDIO_NUM_CHANNELS, &srcCh);
                }
                if (srcRate < 8000 || srcRate > 192000) srcRate = targetRate;
                if (srcCh == 0) srcCh = 2;
                size_t maxSrcFrames = static_cast<size_t>(srcRate) * maxSeconds;
                std::vector<float> raw;
                raw.reserve(std::min<size_t>(maxSrcFrames, srcRate * 4) * 2);

                while (raw.size() / 2 < maxSrcFrames) {
                    DWORD streamIdx = 0, flags = 0;
                    LONGLONG ts = 0;
                    ComPtr<IMFSample> sample;
                    hr = reader->ReadSample(static_cast<DWORD>(MF_SOURCE_READER_FIRST_AUDIO_STREAM), 0, &streamIdx, &flags, &ts, &sample);
                    if (FAILED(hr) || (flags & MF_SOURCE_READERF_ENDOFSTREAM)) break;
                    if (flags & MF_SOURCE_READERF_CURRENTMEDIATYPECHANGED) {
                        ComPtr<IMFMediaType> newActual;
                        if (SUCCEEDED(reader->GetCurrentMediaType(static_cast<DWORD>(MF_SOURCE_READER_FIRST_AUDIO_STREAM), &newActual)) && newActual) {
                            uint32_t nr = srcRate, nc = srcCh;
                            newActual->GetUINT32(MF_MT_AUDIO_SAMPLES_PER_SECOND, &nr);
                            newActual->GetUINT32(MF_MT_AUDIO_NUM_CHANNELS, &nc);
                            if (nr >= 8000 && nr <= 192000) srcRate = nr;
                            if (nc > 0) srcCh = nc;
                            maxSrcFrames = static_cast<size_t>(srcRate) * maxSeconds;
                        }
                    }
                    if (!sample) continue;
                    ComPtr<IMFMediaBuffer> buf;
                    if (FAILED(sample->ConvertToContiguousBuffer(&buf)) || !buf) continue;
                    BYTE* data = nullptr;
                    DWORD maxLen = 0, curLen = 0;
                    if (FAILED(buf->Lock(&data, &maxLen, &curLen)) || !data || curLen == 0) continue;
                    size_t bpf = static_cast<size_t>(srcCh) * (usePcm16 ? sizeof(int16_t) : sizeof(float));
                    size_t nf = (bpf > 0) ? (curLen / bpf) : 0;
                    if (usePcm16) {
                        const int16_t* s = reinterpret_cast<const int16_t*>(data);
                        for (size_t f = 0; f < nf && raw.size() / 2 < maxSrcFrames; ++f) {
                            float l = static_cast<float>(s[f * srcCh]) / 32768.0f;
                            float r = (srcCh > 1) ? (static_cast<float>(s[f * srcCh + 1]) / 32768.0f) : l;
                            raw.push_back(l);
                            raw.push_back(r);
                        }
                    } else {
                        const float* s = reinterpret_cast<const float*>(data);
                        for (size_t f = 0; f < nf && raw.size() / 2 < maxSrcFrames; ++f) {
                            float l = std::isfinite(s[f * srcCh]) ? s[f * srcCh] : 0.0f;
                            float r = (srcCh > 1 && std::isfinite(s[f * srcCh + 1])) ? s[f * srcCh + 1] : l;
                            raw.push_back(l);
                            raw.push_back(r);
                        }
                    }
                    buf->Unlock();
                }

                if (!raw.empty()) {
                    size_t srcFrames = raw.size() / 2;
                    if (srcRate == targetRate) {
                        outStereo = std::move(raw);
                    } else {
                        double ratio = static_cast<double>(srcRate) / static_cast<double>(targetRate);
                        size_t dstFrames = static_cast<size_t>(static_cast<double>(srcFrames) / ratio);
                        outStereo.resize(dstFrames * 2);
                        for (size_t i = 0; i < dstFrames; ++i) {
                            double pos = static_cast<double>(i) * ratio;
                            size_t idx = std::min(srcFrames - 1, static_cast<size_t>(pos));
                            size_t idx1 = std::min(srcFrames - 1, idx + 1);
                            float frac = static_cast<float>(pos - static_cast<double>(idx));
                            outStereo[i * 2] = raw[idx * 2] + (raw[idx1 * 2] - raw[idx * 2]) * frac;
                            outStereo[i * 2 + 1] = raw[idx * 2 + 1] + (raw[idx1 * 2 + 1] - raw[idx * 2 + 1]) * frac;
                        }
                    }
                    size_t df = outStereo.size() / 2;
                    size_t fi = std::min(df, static_cast<size_t>(targetRate * 3 / 1000));
                    size_t fo = std::min(df, static_cast<size_t>(targetRate * 25 / 1000));
                    for (size_t i = 0; i < fi; ++i) {
                        float g = static_cast<float>(i) / std::max<size_t>(1, fi);
                        outStereo[i * 2] *= g;
                        outStereo[i * 2 + 1] *= g;
                    }
                    for (size_t i = 0; i < fo; ++i) {
                        float g = static_cast<float>(i) / std::max<size_t>(1, fo);
                        size_t k = df - 1 - i;
                        outStereo[k * 2] *= g;
                        outStereo[k * 2 + 1] *= g;
                    }
                    ok = true;
                }
            }
        }
        MFShutdown();
        return ok;
    }

    std::mutex cacheMutex_;
    std::map<std::wstring, CachedClip> fileCache_;

    std::mutex voiceMutex_;
    Voice activeVoice_;
    Voice fadingOutVoice_;
};

class AudioEngine {
public:
    static AudioEngine& Instance() {
        static AudioEngine eng;
        return eng;
    }

    int ProbeProcessLoopback(int* outHResult) {
        ScopedCom com(COINIT_MULTITHREADED);
        ComPtr<IAudioClient> client;
        // Exclude current process as a safe harmless probe
        HRESULT hr = ActivateProcessLoopbackClient(GetCurrentProcessId(), true, client);
        if (SUCCEEDED(hr) && client) {
            WAVEFORMATEX fmt = MakeStereoFloatFormat(48000);
            hr = client->Initialize(
                AUDCLNT_SHAREMODE_SHARED,
                AUDCLNT_STREAMFLAGS_LOOPBACK | AUDCLNT_STREAMFLAGS_EVENTCALLBACK,
                200000, // 20ms in 100ns units
                0,
                &fmt,
                nullptr);
            if (hr == AUDCLNT_E_UNSUPPORTED_FORMAT) {
                WAVEFORMATEX pcm = MakeStereoPcm16Format(48000);
                hr = client->Initialize(
                    AUDCLNT_SHAREMODE_SHARED,
                    AUDCLNT_STREAMFLAGS_LOOPBACK | AUDCLNT_STREAMFLAGS_EVENTCALLBACK,
                    200000,
                    0,
                    &pcm,
                    nullptr);
            }
        }
        bool supported = SUCCEEDED(hr);
        processLoopbackSupported_.store(supported ? 1 : 0);
        if (outHResult) *outHResult = static_cast<int>(hr);
        return supported ? 1 : 0;
    }

    static inline float ClampFinite(float v, float lo, float hi, float fallback) {
        return std::isfinite(v) ? std::max(lo, std::min(hi, v)) : fallback;
    }

    static std::wstring BoundedWide(const wchar_t* s, size_t maxChars) {
        if (!s || maxChars == 0) return std::wstring();
        return std::wstring(s, wcsnlen(s, maxChars));
    }

    void SetMixParams(int mixMode, float micGain, float musicGain, int duckingEnabled, float duckingAmount, float duckingThreshold) {
        mixMode_.store(std::max(0, std::min(2, mixMode)));
        micGain_.store(ClampFinite(micGain, 0.0f, 2.5f, 1.0f));
        musicGain_.store(ClampFinite(musicGain, 0.0f, 5.0f, 1.0f));
        duckingEnabled_.store(duckingEnabled != 0);
        duckingAmount_.store(ClampFinite(duckingAmount, 0.0f, 1.0f, 0.55f));
        duckingThreshold_.store(ClampFinite(duckingThreshold, 0.002f, 0.5f, 0.025f));
    }

    void SetDuckingTiming(int holdMs, int releaseMs) {
        duckHoldMs_.store(std::max(200, std::min(4000, holdMs)));
        duckReleaseMs_.store(std::max(300, std::min(5000, releaseMs)));
    }

    void SetExternalCompGain(float compGain) {
        if (!std::isfinite(compGain) || compGain < 1.0f) compGain = 1.0f;
        if (compGain > 2600.0f) compGain = 2600.0f;
        externalCompGain_.store(compGain);
    }

    void SetDspOptions(int noiseGateEnabled, int musicBoostEnabled) {
        noiseGateEnabled_.store(noiseGateEnabled != 0);
        musicBoostEnabled_.store(musicBoostEnabled != 0);
    }

    void SetNoiseGateStrength(float strength) {
        float clamped = std::isfinite(strength) ? std::max(0.0f, std::min(1.0f, strength)) : 0.55f;
        noiseGateStrength_.store(clamped);
    }

    void SetLimiterParams(int enabled, float thresholdDb) {
        limiterEnabled_.store(enabled != 0);
        float clamped = std::isfinite(thresholdDb) ? std::max(-12.0f, std::min(-0.1f, thresholdDb)) : -3.0f;
        limiterThreshDb_.store(clamped);
    }

    void SetEqParams(int enabled, const float* bandGainsDb20, float preampDb, float stereoWidth) {
        if (bandGainsDb20) {
            for (int i = 0; i < kEqBandCount; ++i) {
                eqBandsDb_[i].store(ClampFinite(bandGainsDb20[i], -24.0f, 24.0f, 0.0f));
            }
        }
        eqPreampDb_.store(ClampFinite(preampDb, -24.0f, 24.0f, -2.0f));
        eqStereoWidth_.store(ClampFinite(stereoWidth, 0.0f, 2.0f, 1.0f));
        eqEnabled_.store(enabled != 0);
        eqVersion_.fetch_add(1);
    }

    void SetMicFx(int preset, float intensity) {
        micFxPreset_.store(std::max(0, std::min(5, preset)));
        micFxIntensity_.store(ClampFinite(intensity, 0.0f, 1.0f, 0.55f));
    }

    void SetMicMute(int muted) {
        micMuted_.store(muted != 0);
    }

    int GetMicMute() const {
        return micMuted_.load() ? 1 : 0;
    }

    void SetMasterGain(float masterGain) {
        float g = std::isfinite(masterGain) ? std::max(0.0f, std::min(1.5f, masterGain)) : 1.0f;
        masterGain_.store(g);
    }

    void SetMasterMute(int muted) {
        masterMuted_.store(muted != 0);
    }

    int GetMasterMute() const {
        return masterMuted_.load() ? 1 : 0;
    }

    void SetLoopbackToAir(int onAir) {
        loopbackToAir_.store(onAir != 0 ? 1 : 0);
    }

    int GetLoopbackToAir() const {
        return loopbackToAir_.load();
    }

    void SetMonitorParams(float monitorGain, int monitorMicEnabled) {
        monitorGain_.store(ClampFinite(monitorGain, 0.0f, 1.5f, 0.8f));
        bool enableMicMon = (monitorMicEnabled != 0);
        bool prev = monitorMicEnabled_.exchange(enableMicMon);
        if (!enableMicMon && prev) {
            micMonRing_.Clear();
        }
    }

    void SetMonitorFollowDuck(int followDuck) {
        monitorFollowDuck_.store(followDuck != 0);
    }

    int UpdateMonitorDevice(const wchar_t* monitorDeviceId) {
        std::lock_guard<std::mutex> mg(monitorMutex_);
        monitorDeviceId_ = monitorDeviceId ? monitorDeviceId : L"";
        if (!isRunning_.load()) return 1;

        stopMonitor_.store(true);
        if (monitorThread_.joinable()) monitorThread_.join();
        stopMonitor_.store(false);
        micMonRing_.Clear();

        if (!monitorDeviceId_.empty() && _wcsicmp(monitorDeviceId_.c_str(), outputDeviceId_.c_str()) != 0) {
            uint32_t engineRate = sampleRate_.load();
            if (engineRate < 16000 || engineRate > 192000) engineRate = 48000;
            monitorThread_ = std::thread(&AudioEngine::MonitorThreadProc, this, engineRate, monitorDeviceId_);
        }
        return 1;
    }

    void DeckSetPaused(int paused) {
        int aIdx = activeDeckIdx_.load();
        if (!decks_[aIdx].isPlaying.load()) return;
        bool p = (paused != 0);
        deckPaused_.store(p);
        if (p) {
            // Immediately stop any fading-out background deck when pausing
            int oIdx = 1 - aIdx;
            if (decks_[oIdx].isPlaying.load()) {
                StopChannelCmd(oIdx);
            }
            deckFadingOut_.store(false);
        } else {
            // Resuming from pause: cancel any stale FadeOut so the track resumes cleanly via 300ms pause envelope
            int ft = decks_[aIdx].fadeType.load();
            if (ft == 2 || ft == 3) {
                decks_[aIdx].fadeType.store(0);
                decks_[aIdx].fadeDurationMs.store(0);
                decks_[aIdx].fadeGen.fetch_add(1);
                deckFadingOut_.store(false);
            }
        }
        decks_[aIdx].cmdCv.notify_one();
    }

    void DeckSetLoop(int loop) {
        bool lp = (loop != 0);
        deckLoop_.store(lp);
        decks_[0].loop.store(lp);
        decks_[1].loop.store(lp);
    }

    void DeckSetTrackGain(float trackGain) {
        float g = std::isfinite(trackGain) ? std::max(0.15f, std::min(4.0f, trackGain)) : 1.0f;
        int aIdx = activeDeckIdx_.load();
        decks_[aIdx].trackGain.store(g);
    }

    int DeckFadeOutStop(int fadeMs) {
        std::lock_guard<std::mutex> guard(deckMutex_);
        int aIdx = activeDeckIdx_.load();
        if (!decks_[aIdx].isPlaying.load() || deckPaused_.load() || deckDuckAutoPaused_.load()) {
            StopBothChannelsLocked();
            return 1;
        }
        int safeMs = std::max(200, std::min(6000, fadeMs));
        decks_[aIdx].fadeType.store(2); // FadeOut
        decks_[aIdx].fadeDurationMs.store(safeMs);
        decks_[aIdx].fadeGen.fetch_add(1);
        deckFadingOut_.store(true);
        return 1;
    }

    void DeckStop() {
        std::lock_guard<std::mutex> guard(deckMutex_);
        StopBothChannelsLocked();
    }

    static int RemapMovedSlotIndex(int idx, int fromIdx, int toIdx) {
        if (idx < 0 || fromIdx < 0 || toIdx < 0 || fromIdx == toIdx) return idx;
        if (idx == fromIdx) return toIdx;
        if (fromIdx < toIdx && idx > fromIdx && idx <= toIdx) return idx - 1;
        if (fromIdx > toIdx && idx >= toIdx && idx < fromIdx) return idx + 1;
        return idx;
    }

    void DeckRemapAfterSlotRemoved(int removedSlotIndex) {
        if (removedSlotIndex < 0) return;
        for (int ch = 0; ch < 2; ++ch) {
            int cur = decks_[ch].activeSlot.load();
            while (cur > removedSlotIndex) {
                if (decks_[ch].activeSlot.compare_exchange_weak(cur, cur - 1)) {
                    break;
                }
            }
        }
    }

    void DeckRemapAfterSlotMoved(int fromSlotIndex, int toSlotIndex) {
        if (fromSlotIndex < 0 || toSlotIndex < 0 || fromSlotIndex == toSlotIndex) return;
        for (int ch = 0; ch < 2; ++ch) {
            int cur = decks_[ch].activeSlot.load();
            for (;;) {
                int next = RemapMovedSlotIndex(cur, fromSlotIndex, toSlotIndex);
                if (next == cur) break;
                if (decks_[ch].activeSlot.compare_exchange_weak(cur, next)) break;
            }
        }
    }

    int SfxPlayFile(int tagId, const wchar_t* filePath, float gain, wchar_t* errBuf, int errBufChars) {
        uint32_t rate = sampleRate_.load();
        if (rate < 16000 || rate > 192000) rate = 48000;
        return sfxEngine_.PlayFile(tagId, filePath, gain, rate, errBuf, errBufChars);
    }

    int SfxGetActiveTag() {
        return sfxEngine_.GetActiveTag();
    }

    void SfxStopAll() {
        sfxEngine_.StopAll();
    }

    void PflSetGain(float gain) {
        if (!std::isfinite(gain)) gain = 0.75f;
        pflGain_.store(std::max(0.0f, std::min(1.5f, gain)));
    }

    void PflRemapAfterSlotRemoved(int removedSlotIndex) {
        if (removedSlotIndex < 0) return;
        int cur = pflActiveSlot_.load();
        while (cur > removedSlotIndex) {
            if (pflActiveSlot_.compare_exchange_weak(cur, cur - 1)) {
                break;
            }
        }
    }

    void PflRemapAfterSlotMoved(int fromSlotIndex, int toSlotIndex) {
        if (fromSlotIndex < 0 || toSlotIndex < 0 || fromSlotIndex == toSlotIndex) return;
        int cur = pflActiveSlot_.load();
        for (;;) {
            int next = RemapMovedSlotIndex(cur, fromSlotIndex, toSlotIndex);
            if (next == cur) break;
            if (pflActiveSlot_.compare_exchange_weak(cur, next)) break;
        }
    }

    void PflStop() {
        std::lock_guard<std::mutex> guard(pflMutex_);
        ++pflGen_;
        stopPfl_.store(true);
        pflIsPlaying_.store(false);
        pflActiveSlot_.store(-1);
        pflPendingSeekMs_.store(-1);
        pflPositionMs_.store(0);
        {
            std::lock_guard<std::mutex> cg(pflCmdMutex_);
            pendingPflCmd_ = PflCommand{};
            pendingPflCmd_.gen = pflGen_.load();
            pendingPflCmd_.isStop = true;
            hasPendingPflCmd_ = true;
        }
        pflCmdCv_.notify_one();
    }

    int PflSeek(int positionMs) {
        if (!pflIsPlaying_.load()) return 0;
        int safeMs = std::max(0, positionMs);
        pflPendingSeekMs_.store(safeMs);
        pflPositionMs_.store(safeMs);
        return 1;
    }

    int PflPlayFile(int slotIndex, const wchar_t* filePath, int startPositionMs, const wchar_t* monitorDeviceId, float gain, wchar_t* errBuf, int errBufChars) {
        if (!filePath || !*filePath) {
            CopyWide(errBuf, errBufChars, L"预听音频路径为空");
            return 0;
        }
        DWORD attrs = GetFileAttributesW(filePath);
        if (attrs == INVALID_FILE_ATTRIBUTES || (attrs & FILE_ATTRIBUTE_DIRECTORY) != 0) {
            CopyWide(errBuf, errBufChars, L"找不到指定的音频文件");
            return 0;
        }

        std::lock_guard<std::mutex> guard(pflMutex_);
        PflSetGain(gain);

        if (!pflThread_.joinable()) {
            pflWorkerExit_.store(false);
            pflThread_ = std::thread(&AudioEngine::PflWorkerThreadProc, this);
        }

        int safeStartMs = std::max(0, startPositionMs);
        uint64_t myGen = ++pflGen_;
        stopPfl_.store(false);
        pflActiveSlot_.store(slotIndex);
        pflPendingSeekMs_.store(-1);
        pflPositionMs_.store(safeStartMs);
        pflIsPlaying_.store(true);

        {
            std::lock_guard<std::mutex> cg(pflCmdMutex_);
            pendingPflCmd_.gen = myGen;
            pendingPflCmd_.isStop = false;
            pendingPflCmd_.slotIndex = slotIndex;
            pendingPflCmd_.filePath = filePath;
            pendingPflCmd_.monitorDeviceId = monitorDeviceId ? monitorDeviceId : L"";
            pendingPflCmd_.startPositionMs = safeStartMs;
            hasPendingPflCmd_ = true;
        }
        pflCmdCv_.notify_one();
        return 1;
    }

    int DeckSeek(int positionMs) {
        int aIdx = activeDeckIdx_.load();
        DeckChannel& ch = decks_[aIdx];
        if (!ch.isPlaying.load()) return 0;
        int dur = ch.durationMs.load();
        int trimEnd = ch.endPosMs.load();
        int effEnd = (trimEnd > 0 && (dur <= 0 || trimEnd < dur)) ? trimEnd : dur;
        int clamped = std::max(0, positionMs);
        if (effEnd > 100) {
            clamped = std::min(effEnd - 50, clamped);
        }
        ch.mixRing.Clear();
        ch.monRing.Clear();
        ch.positionMs.store(clamped);
        ch.pendingSeekMs.store(clamped);
        ch.cmdCv.notify_one();
        return 1;
    }

    void DeckSetTrimRange(int startPositionMs, int endPositionMs) {
        int aIdx = activeDeckIdx_.load();
        DeckChannel& ch = decks_[aIdx];
        ch.startPosMs.store(std::max(0, startPositionMs));
        ch.endPosMs.store(std::max(0, endPositionMs));
        ch.cmdCv.notify_one();
    }

    int DeckPlayFile(int slotIndex, const wchar_t* filePath, int startPositionMs, int loop, wchar_t* errBuf, int errBufChars) {
        return DeckPlayFileTrim(slotIndex, filePath, startPositionMs, 0, loop, 1.0f, 0, errBuf, errBufChars);
    }

    int DeckPlayFileEx(int slotIndex, const wchar_t* filePath, int startPositionMs, int loop, float trackGain, int crossfadeMs, wchar_t* errBuf, int errBufChars) {
        return DeckPlayFileTrim(slotIndex, filePath, startPositionMs, 0, loop, trackGain, crossfadeMs, errBuf, errBufChars);
    }

    int DeckPlayFileTrim(int slotIndex, const wchar_t* filePath, int startPositionMs, int endPositionMs, int loop, float trackGain, int crossfadeMs, wchar_t* errBuf, int errBufChars) {
        if (!filePath || !*filePath) {
            CopyWide(errBuf, errBufChars, L"音频文件路径为空");
            return 0;
        }
        DWORD attrs = GetFileAttributesW(filePath);
        if (attrs == INVALID_FILE_ATTRIBUTES || (attrs & FILE_ATTRIBUTE_DIRECTORY) != 0) {
            CopyWide(errBuf, errBufChars, L"找不到指定的音频文件");
            return 0;
        }

        std::lock_guard<std::mutex> guard(deckMutex_);

        uint32_t engineRate = sampleRate_.load();
        if (engineRate < 16000 || engineRate > 192000) engineRate = 48000;
        size_t wantFrames = (static_cast<size_t>(engineRate) * 1500) / 1000;
        EnsureDeckBuffersLocked(wantFrames);

        float safeGain = std::isfinite(trackGain) ? std::max(0.15f, std::min(4.0f, trackGain)) : 1.0f;
        int oldIdx = activeDeckIdx_.load();
        bool canCrossfade = (crossfadeMs >= 100) && decks_[oldIdx].isPlaying.load() && !deckPaused_.load() && !deckDuckAutoPaused_.load();
        int newIdx = oldIdx;

        if (canCrossfade) {
            int safeFadeMs = std::max(100, std::min(6000, crossfadeMs));
            // Trigger equal-power FadeOut on outgoing deck channel
            decks_[oldIdx].fadeType.store(2);
            decks_[oldIdx].fadeDurationMs.store(safeFadeMs);
            decks_[oldIdx].fadeGen.fetch_add(1);

            newIdx = 1 - oldIdx;
            if (slotIndex == -2) {
                // Hourly time signal must start its 1st pip at full amplitude (no fade-in ramp)
                decks_[newIdx].fadeType.store(0);
                decks_[newIdx].fadeDurationMs.store(0);
            } else {
                decks_[newIdx].fadeType.store(1); // Equal-power FadeIn
                decks_[newIdx].fadeDurationMs.store(safeFadeMs);
            }
            decks_[newIdx].fadeGen.fetch_add(1);
        } else {
            // Clean hard switch: cancel the inactive background channel immediately
            int otherIdx = 1 - oldIdx;
            if (decks_[otherIdx].isPlaying.load()) {
                StopChannelCmd(otherIdx);
            }
            if (crossfadeMs <= -100) {
                // Negative crossfadeMs requests a clean equal-power Fade-In from silence (e.g. post-time-signal song entry)
                int safeFadeInMs = std::max(100, std::min(6000, -crossfadeMs));
                decks_[newIdx].fadeType.store(1);
                decks_[newIdx].fadeDurationMs.store(safeFadeInMs);
                decks_[newIdx].fadeGen.fetch_add(1);
            } else {
                decks_[newIdx].fadeType.store(0);
                decks_[newIdx].fadeDurationMs.store(0);
                decks_[newIdx].fadeGen.fetch_add(1);
            }
        }

        DeckChannel& ch = decks_[newIdx];
        if (!ch.workerThread.joinable()) {
            ch.workerExit.store(false);
            ch.workerThread = std::thread(&AudioEngine::DeckWorkerThreadProc, this, newIdx);
        }

        int safeStartMs = std::max(0, startPositionMs);
        int safeEndMs = std::max(0, endPositionMs);
        if (safeEndMs > 0 && safeEndMs <= safeStartMs + 200) safeEndMs = 0;
        uint64_t myGen = ch.gen.load() + 1;
        ch.stopFlag.store(false);
        ch.loop.store(loop != 0);
        deckLoop_.store(loop != 0);
        deckPaused_.store(false);
        deckDuckAutoPaused_.store(false);
        deckFadingOut_.store(false);
        ch.trackGain.store(safeGain);
        ch.activeSlot.store(slotIndex);
        ch.gen.store(myGen); // Publish gen AFTER activeSlot so audio threads always see the matching slotIndex
        ch.startPosMs.store(safeStartMs);
        ch.endPosMs.store(safeEndMs);
        ch.pendingSeekMs.store(-1);
        ch.positionMs.store(safeStartMs);
        ch.durationMs.store(0);
        ch.isPlaying.store(true);
        deckLevel_.store(0.0f);

        ch.mixRing.Clear();
        ch.monRing.Clear();

        {
            std::lock_guard<std::mutex> cg(ch.cmdMutex);
            ch.pendingCmd.gen = myGen;
            ch.pendingCmd.isStop = false;
            ch.pendingCmd.slotIndex = slotIndex;
            ch.pendingCmd.filePath = filePath;
            ch.pendingCmd.engineRate = engineRate;
            ch.pendingCmd.startPositionMs = safeStartMs;
            ch.pendingCmd.endPositionMs = safeEndMs;
            ch.pendingCmd.loop = (loop != 0);
            ch.hasPendingCmd = true;
        }
        if (canCrossfade) {
            // Publish activeDeckIdx_ ONLY AFTER decks_[newIdx] state & pendingCmd are fully initialized
            activeDeckIdx_.store(newIdx);
        }
        ch.cmdCv.notify_one();
        return 1;
    }

    int RecStart(const wchar_t* filePath, int bitrateBps, wchar_t* errBuf, int errBufChars) {
        if (!filePath || !*filePath) {
            CopyWide(errBuf, errBufChars, L"录音输出路径为空");
            return 0;
        }
        RecStop();

        std::lock_guard<std::mutex> guard(recMutex_);
        uint32_t engineRate = sampleRate_.load();
        if (engineRate < 16000 || engineRate > 192000) engineRate = 48000;
        uint32_t encRate = (engineRate == 44100 || engineRate == 48000) ? engineRate : 48000;
        recSampleRate_.store(encRate);
        recFramesWritten_.store(0);
        recRing_.Resize(static_cast<size_t>(engineRate) * 2); // 2s lock-free ring
        recRing_.Clear();
        recStopRequested_.store(false);
        recStartHr_.store(E_FAIL);
        if (!recReadyEvent_.Get()) recReadyEvent_.Reset(CreateEventW(nullptr, TRUE, FALSE, nullptr));
        else ResetEvent(recReadyEvent_.Get());
        if (!recEvent_.Get()) recEvent_.Reset(CreateEventW(nullptr, FALSE, FALSE, nullptr));
        else ResetEvent(recEvent_.Get());
        recFilePath_ = filePath;
        recBitrateBps_ = (bitrateBps >= 32000 && bitrateBps <= 320000) ? bitrateBps : 96000;

        recThread_ = std::thread(&AudioEngine::RecWorkerThreadProc, this, recFilePath_, engineRate, recBitrateBps_);
        WaitForSingleObject(recReadyEvent_.Get(), 4000);
        HRESULT hr = recStartHr_.load();
        if (FAILED(hr)) {
            recStopRequested_.store(true);
            if (recEvent_.Get()) SetEvent(recEvent_.Get());
            if (recThread_.joinable()) recThread_.join();
            recActive_.store(false);
            FormatHrError(errBuf, errBufChars, L"启动 AAC (.m4a) 录音编码器失败", hr);
            return 0;
        }
        return 1;
    }

    void RecStop() {
        std::lock_guard<std::mutex> guard(recMutex_);
        if (!recThread_.joinable()) {
            recActive_.store(false);
            return;
        }
        recActive_.store(false);
        recStopRequested_.store(true);
        if (recEvent_.Get()) SetEvent(recEvent_.Get());
        recThread_.join();
        recRing_.Clear();
    }

    void GetStatus(MMM_RuntimeStatus* out) {
        if (!out) return;
        int aIdx = activeDeckIdx_.load();
        DeckChannel& ch = decks_[aIdx];
        uint32_t recRate = std::max<uint32_t>(1, recSampleRate_.load());

        out->isRunning = isRunning_.load() ? 1 : 0;
        out->sampleRate = static_cast<int>(sampleRate_.load());
        out->channels = kOutChannels;
        out->processLoopbackSupported = processLoopbackSupported_.load();
        out->isDuckingActive = isDuckingActive_.load() ? 1 : 0;
        out->micLevel = micLevel_.load();
        out->musicLevel = musicLevel_.load();
        out->outputLevel = outputLevel_.load();
        out->micPackets = micPackets_.load();
        out->musicPackets = musicPackets_.load();
        out->renderCallbacks = renderCallbacks_.load();
        out->lastMusicErrorHr = lastMusicErrorHr_.load();
        out->deckIsPlaying = ch.isPlaying.load() ? 1 : 0;
        out->deckIsPaused = deckPaused_.load() ? 1 : 0;
        out->deckActiveSlot = ch.activeSlot.load();
        out->deckPositionMs = ch.positionMs.load();
        out->deckDurationMs = ch.durationMs.load();
        out->deckLevel = deckLevel_.load();
        out->currentDuckGain = currentDuckGain_.load();
        out->deckDuckAutoPaused = deckDuckAutoPaused_.load() ? 1 : 0;
        out->pflIsPlaying = pflIsPlaying_.load() ? 1 : 0;
        out->pflActiveSlot = pflActiveSlot_.load();
        out->pflPositionMs = pflPositionMs_.load();
        out->deckIsFadingOut = deckFadingOut_.load() ? 1 : 0;
        out->recIsRecording = recActive_.load() ? 1 : 0;
        out->recElapsedMs = recActive_.load()
            ? static_cast<int>((recFramesWritten_.load() * 1000ULL) / static_cast<uint64_t>(recRate))
            : 0;
    }

    int Start(const MMM_StartConfig* cfg, wchar_t* errBuf, int errBufChars) {
        std::lock_guard<std::mutex> guard(ctrlMutex_);
        StopInternal();

        if (!cfg) {
            CopyWide(errBuf, errBufChars, L"配置参数为空");
            return 0;
        }
        if (cfg->outputDeviceId[0] == L'\0') {
            CopyWide(errBuf, errBufChars, L"未选择输出设备（例如 VB-Cable 的 CABLE Input）");
            return 0;
        }

        ScopedCom com(COINIT_MULTITHREADED);
        ComPtr<IMMDeviceEnumerator> enumerator;
        HRESULT hr = CoCreateInstance(__uuidof(MMDeviceEnumerator), nullptr, CLSCTX_ALL, IID_PPV_ARGS(&enumerator));
        if (FAILED(hr)) {
            FormatHrError(errBuf, errBufChars, L"创建音频设备枚举器失败", hr);
            return 0;
        }

        // Open output device first to determine the engine sample rate
        ComPtr<IMMDevice> outDev;
        hr = OpenDeviceByIdOrDefault(enumerator.Get(), eRender, cfg->outputDeviceId, outDev);
        if (FAILED(hr)) {
            FormatHrError(errBuf, errBufChars, L"打开输出设备失败", hr);
            return 0;
        }

        ComPtr<IAudioClient> outClient;
        hr = outDev->Activate(__uuidof(IAudioClient), CLSCTX_ALL, nullptr, reinterpret_cast<void**>(outClient.GetAddressOf()));
        if (FAILED(hr)) {
            FormatHrError(errBuf, errBufChars, L"激活输出音频客户端失败", hr);
            return 0;
        }

        WAVEFORMATEX* mixFmtPtr = nullptr;
        hr = outClient->GetMixFormat(&mixFmtPtr);
        if (FAILED(hr) || !mixFmtPtr) {
            FormatHrError(errBuf, errBufChars, L"获取输出设备采样率失败", hr);
            return 0;
        }
        ScopedTaskMem mixFmtGuard(mixFmtPtr);
        uint32_t engineRate = mixFmtPtr->nSamplesPerSec;
        if (engineRate < 16000 || engineRate > 192000) engineRate = 48000;
        outClient.Reset();
        outDev.Reset();

        // Store config with bounded string lengths from FFI fixed wchar_t[256] fields
        micDeviceId_ = BoundedWide(cfg->micDeviceId, 256);
        outputDeviceId_ = BoundedWide(cfg->outputDeviceId, 256);
        musicSourceMode_ = cfg->musicSourceMode;
        targetPid_ = cfg->targetPid;
        loopbackDeviceId_ = BoundedWide(cfg->loopbackDeviceId, 256);
        monitorDeviceId_ = BoundedWide(cfg->monitorDeviceId, 256);
        sampleRate_.store(engineRate);

        size_t ringFrames = (static_cast<size_t>(engineRate) * kMaxRingMs) / 1000;
        micRing_.Resize(ringFrames);
        musicRing_.Resize(ringFrames);
        micMonRing_.Resize((static_cast<size_t>(engineRate) * 120) / 1000);
        sfxMonRing_.Resize((static_cast<size_t>(engineRate) * 200) / 1000);
        sfxMonRing_.Clear();
        size_t deckRingFrames = (static_cast<size_t>(engineRate) * 600) / 1000;
        EnsureDeckBuffersLocked(deckRingFrames);

        micPackets_.store(0);
        musicPackets_.store(0);
        renderCallbacks_.store(0);
        micLevel_.store(0.0f);
        musicLevel_.store(0.0f);
        outputLevel_.store(0.0f);
        isDuckingActive_.store(false);
        deckDuckAutoPaused_.store(false);
        micMuted_.store(false);
        lastMusicErrorHr_.store(S_OK);

        stopAll_.store(false);
        stopMusic_.store(false);
        stopMonitor_.store(false);

        // Start threads
        renderReadyEvent_.Reset(CreateEventW(nullptr, TRUE, FALSE, nullptr));
        renderStartHr_.store(E_FAIL);
        renderThread_ = std::thread(&AudioEngine::RenderThreadProc, this, engineRate);
        WaitForSingleObject(renderReadyEvent_.Get(), 5000);
        if (FAILED(renderStartHr_.load())) {
            HRESULT rhr = renderStartHr_.load();
            StopInternal();
            FormatHrError(errBuf, errBufChars, L"启动输出设备渲染失败", rhr);
            return 0;
        }

        micReadyEvent_.Reset(CreateEventW(nullptr, TRUE, FALSE, nullptr));
        micStartHr_.store(E_FAIL);
        micThread_ = std::thread(&AudioEngine::MicCaptureThreadProc, this, engineRate, micDeviceId_);
        WaitForSingleObject(micReadyEvent_.Get(), 5000);
        if (FAILED(micStartHr_.load())) {
            HRESULT mhr = micStartHr_.load();
            StopInternal();
            FormatHrError(errBuf, errBufChars, L"启动麦克风采集失败", mhr);
            return 0;
        }

        StartMusicThreadLocked(musicSourceMode_, targetPid_, loopbackDeviceId_, engineRate);

        // Start optional local headphone monitor thread for Soundboard deck + mic ear-monitor
        {
            std::lock_guard<std::mutex> mg(monitorMutex_);
            stopMonitor_.store(false);
            if (!monitorDeviceId_.empty() && _wcsicmp(monitorDeviceId_.c_str(), outputDeviceId_.c_str()) != 0) {
                monitorThread_ = std::thread(&AudioEngine::MonitorThreadProc, this, engineRate, monitorDeviceId_);
            }
        }

        isRunning_.store(true);
        return 1;
    }

    int UpdateMusicSource(int musicSourceMode, uint32_t targetPid, const wchar_t* loopbackDeviceId, wchar_t* errBuf, int errBufChars) {
        std::lock_guard<std::mutex> guard(ctrlMutex_);
        musicSourceMode_ = musicSourceMode;
        targetPid_ = targetPid;
        loopbackDeviceId_ = loopbackDeviceId ? loopbackDeviceId : L"";

        if (!isRunning_.load()) return 1;

        StopMusicThreadLocked();
        musicRing_.Clear();
        musicLevel_.store(0.0f);
        lastMusicErrorHr_.store(S_OK);
        StartMusicThreadLocked(musicSourceMode_, targetPid_, loopbackDeviceId_, sampleRate_.load());
        if (FAILED(lastMusicErrorHr_.load()) && musicSourceMode != 3) {
            FormatHrError(errBuf, errBufChars, L"切换音源失败", lastMusicErrorHr_.load());
            return 0;
        }
        return 1;
    }

    void Stop() {
        std::lock_guard<std::mutex> guard(ctrlMutex_);
        externalCompGain_.store(1.0f);
        micMuted_.store(false);
        StopInternal();
    }

private:
    struct HandleHolder {
        HANDLE h = nullptr;
        ~HandleHolder() {
            if (h) CloseHandle(h);
        }
        void Reset(HANDLE nh = nullptr) {
            if (h) CloseHandle(h);
            h = nh;
        }
        HANDLE Get() const { return h; }
    };

    void StopInternal() {
        RecStop(); // Always finalize .m4a cleanly before halting audio threads!
        stopAll_.store(true);
        stopMusic_.store(true);
        stopMonitor_.store(true);
        {
            std::lock_guard<std::mutex> dg(deckMutex_);
            StopDeckDecoderLocked();
        }
        {
            std::lock_guard<std::mutex> pg(pflMutex_);
            StopPflDecoderLocked();
        }
        if (musicThread_.joinable()) musicThread_.join();
        if (micThread_.joinable()) micThread_.join();
        if (renderThread_.joinable()) renderThread_.join();
        {
            std::lock_guard<std::mutex> mg(monitorMutex_);
            if (monitorThread_.joinable()) monitorThread_.join();
        }
        isRunning_.store(false);
        isDuckingActive_.store(false);
        currentDuckGain_.store(1.0f);
        micLevel_.store(0.0f);
        musicLevel_.store(0.0f);
        outputLevel_.store(0.0f);
        deckLevel_.store(0.0f);
        micRing_.Clear();
        musicRing_.Clear();
        micMonRing_.Clear();
        sfxMonRing_.Clear();
        sfxEngine_.ResetImmediate();
        decks_[0].mixRing.Clear();
        decks_[0].monRing.Clear();
        decks_[1].mixRing.Clear();
        decks_[1].monRing.Clear();
    }

    void EnsureDeckBuffersLocked(size_t frames) {
        if (deckRingCapacityFrames_ != frames) {
            decks_[0].mixRing.Resize(frames);
            decks_[0].monRing.Resize(frames);
            decks_[1].mixRing.Resize(frames);
            decks_[1].monRing.Resize(frames);
            deckRingCapacityFrames_ = frames;
        }
    }

    void StopChannelCmd(int idx) {
        DeckChannel& ch = decks_[idx];
        ++ch.gen;
        ch.stopFlag.store(true);
        ch.isPlaying.store(false);
        ch.activeSlot.store(-1);
        ch.startPosMs.store(0);
        ch.pendingSeekMs.store(-1);
        ch.positionMs.store(0);
        ch.durationMs.store(0);
        ch.fadeType.store(0);
        ch.fadeGen.fetch_add(1);
        ch.mixRing.Clear();
        ch.monRing.Clear();
        {
            std::lock_guard<std::mutex> cg(ch.cmdMutex);
            ch.pendingCmd = DeckCommand{};
            ch.pendingCmd.gen = ch.gen.load();
            ch.pendingCmd.isStop = true;
            ch.hasPendingCmd = true;
        }
        ch.cmdCv.notify_one();
    }

    void StopBothChannelsLocked() {
        deckPaused_.store(false);
        deckDuckAutoPaused_.store(false);
        deckFadingOut_.store(false);
        StopChannelCmd(0);
        StopChannelCmd(1);
        deckLevel_.store(0.0f);
    }

    void StopDeckDecoderLocked() {
        for (int idx = 0; idx < 2; ++idx) {
            DeckChannel& ch = decks_[idx];
            ++ch.gen;
            ch.stopFlag.store(true);
            ch.workerExit.store(true);
            {
                std::lock_guard<std::mutex> cg(ch.cmdMutex);
                ch.hasPendingCmd = false;
            }
            ch.cmdCv.notify_all();
            if (ch.workerThread.joinable()) ch.workerThread.join();
            ch.workerExit.store(false);
            ch.stopFlag.store(false);
            ch.mixRing.Clear();
            ch.monRing.Clear();
            ch.isPlaying.store(false);
            ch.activeSlot.store(-1);
            ch.startPosMs.store(0);
            ch.pendingSeekMs.store(-1);
            ch.positionMs.store(0);
            ch.durationMs.store(0);
            ch.fadeType.store(0);
        }
        deckPaused_.store(false);
        deckDuckAutoPaused_.store(false);
        deckFadingOut_.store(false);
        deckLevel_.store(0.0f);
    }

    void StopPflDecoderLocked() {
        ++pflGen_;
        stopPfl_.store(true);
        pflWorkerExit_.store(true);
        {
            std::lock_guard<std::mutex> cg(pflCmdMutex_);
            hasPendingPflCmd_ = false;
        }
        pflCmdCv_.notify_all();
        if (pflThread_.joinable()) pflThread_.join();
        pflWorkerExit_.store(false);
        stopPfl_.store(false);
        pflIsPlaying_.store(false);
        pflActiveSlot_.store(-1);
        pflPendingSeekMs_.store(-1);
        pflPositionMs_.store(0);
    }

    // Strict Virtual-Cable Leak Guard: PFL NEVER opens CABLE Input / VB-Audio endpoints.
    static HRESULT OpenSafePhysicalMonitorDevice(IMMDeviceEnumerator* en, const std::wstring& requestedId, ComPtr<IMMDevice>& outDev) {
        outDev.Reset();
        if (!en) return E_POINTER;

        ComPtr<IMMDevice> candidate;
        if (SUCCEEDED(OpenDeviceByIdOrDefault(en, eRender, requestedId.c_str(), candidate)) && candidate) {
            if (!IsVirtualCableName(GetDeviceFriendlyName(candidate.Get()))) {
                outDev = candidate;
                return S_OK;
            }
        }

        // Fallback: enumerate active render endpoints and pick first non-virtual physical device
        ComPtr<IMMDeviceCollection> col;
        if (SUCCEEDED(en->EnumAudioEndpoints(eRender, DEVICE_STATE_ACTIVE, &col)) && col) {
            UINT count = 0;
            if (SUCCEEDED(col->GetCount(&count))) {
                for (UINT i = 0; i < count; ++i) {
                    ComPtr<IMMDevice> d;
                    if (SUCCEEDED(col->Item(i, &d)) && d) {
                        if (!IsVirtualCableName(GetDeviceFriendlyName(d.Get()))) {
                            outDev = d;
                            return S_OK;
                        }
                    }
                }
            }
        }
        return E_FAIL;
    }

    struct PflCommand {
        uint64_t gen = 0;
        bool isStop = false;
        int slotIndex = -1;
        std::wstring filePath;
        std::wstring monitorDeviceId;
        int startPositionMs = 0;
    };

    void PflWorkerThreadProc() {
        ScopedCom com(COINIT_MULTITHREADED);
        if (FAILED(MFStartup(MF_VERSION, MFSTARTUP_NOSOCKET))) {
            pflIsPlaying_.store(false);
            pflActiveSlot_.store(-1);
            return;
        }

        std::vector<float> decoded;
        std::vector<float> resampled;
        std::vector<float> pcmQueue;
        std::vector<float> outBlock;

        while (!pflWorkerExit_.load()) {
            PflCommand cmd;
            {
                std::unique_lock<std::mutex> lk(pflCmdMutex_);
                pflCmdCv_.wait(lk, [&]() {
                    return pflWorkerExit_.load() || hasPendingPflCmd_;
                });
                if (pflWorkerExit_.load()) break;
                cmd = std::move(pendingPflCmd_);
                hasPendingPflCmd_ = false;
            }

            if (cmd.isStop || pflGen_.load() != cmd.gen || stopPfl_.load()) {
                continue;
            }

            const uint64_t myGen = cmd.gen;

            ComPtr<IMMDeviceEnumerator> enumerator;
            ComPtr<IMMDevice> dev;
            ComPtr<IAudioClient> client;
            if (FAILED(CoCreateInstance(__uuidof(MMDeviceEnumerator), nullptr, CLSCTX_ALL, IID_PPV_ARGS(&enumerator))) ||
                FAILED(OpenSafePhysicalMonitorDevice(enumerator.Get(), cmd.monitorDeviceId, dev)) || !dev ||
                FAILED(dev->Activate(__uuidof(IAudioClient), CLSCTX_ALL, nullptr, reinterpret_cast<void**>(client.GetAddressOf())))) {
                if (pflGen_.load() == myGen && !stopPfl_.load()) {
                    pflIsPlaying_.store(false);
                    pflActiveSlot_.store(-1);
                    pflPositionMs_.store(0);
                }
                continue;
            }

            FormatInfo monFmt{};
            WAVEFORMATEX desired = MakeStereoFloatFormat(48000);
            REFERENCE_TIME bufDur = 300000; // 30ms
            HRESULT hr = client->Initialize(
                AUDCLNT_SHAREMODE_SHARED,
                AUDCLNT_STREAMFLAGS_EVENTCALLBACK | AUDCLNT_STREAMFLAGS_AUTOCONVERTPCM | AUDCLNT_STREAMFLAGS_SRC_DEFAULT_QUALITY,
                bufDur, 0, &desired, nullptr);
            if (SUCCEEDED(hr)) {
                monFmt = ParseWaveFormat(&desired);
            } else {
                WAVEFORMATEX* mixPtr = nullptr;
                if (SUCCEEDED(client->GetMixFormat(&mixPtr)) && mixPtr) {
                    ScopedTaskMem mg(mixPtr);
                    hr = client->Initialize(AUDCLNT_SHAREMODE_SHARED, AUDCLNT_STREAMFLAGS_EVENTCALLBACK, bufDur, 0, mixPtr, nullptr);
                    if (SUCCEEDED(hr)) monFmt = ParseWaveFormat(mixPtr);
                }
            }
            ScopedHandle evt(CreateEventW(nullptr, FALSE, FALSE, nullptr));
            UINT32 bufFrames = 0;
            ComPtr<IAudioRenderClient> rc;
            if (FAILED(hr) || !evt || FAILED(client->SetEventHandle(evt)) ||
                FAILED(client->GetBufferSize(&bufFrames)) || bufFrames == 0 ||
                FAILED(client->GetService(IID_PPV_ARGS(&rc)))) {
                if (pflGen_.load() == myGen && !stopPfl_.load()) {
                    pflIsPlaying_.store(false);
                    pflActiveSlot_.store(-1);
                    pflPositionMs_.store(0);
                }
                continue;
            }

            ComPtr<IMFSourceReader> reader;
            hr = MFCreateSourceReaderFromURL(cmd.filePath.c_str(), nullptr, &reader);
            if (pflGen_.load() != myGen || stopPfl_.load() || pflWorkerExit_.load()) continue;
            if (FAILED(hr) || !reader) {
                if (pflGen_.load() == myGen && !stopPfl_.load()) {
                    pflIsPlaying_.store(false);
                    pflActiveSlot_.store(-1);
                    pflPositionMs_.store(0);
                }
                continue;
            }
            reader->SetStreamSelection(static_cast<DWORD>(MF_SOURCE_READER_ALL_STREAMS), FALSE);
            reader->SetStreamSelection(static_cast<DWORD>(MF_SOURCE_READER_FIRST_AUDIO_STREAM), TRUE);

            bool usePcm16 = false;
            ComPtr<IMFMediaType> partial;
            if (SUCCEEDED(MFCreateMediaType(&partial))) {
                partial->SetGUID(MF_MT_MAJOR_TYPE, MFMediaType_Audio);
                partial->SetGUID(MF_MT_SUBTYPE, MFAudioFormat_Float);
                hr = reader->SetCurrentMediaType(static_cast<DWORD>(MF_SOURCE_READER_FIRST_AUDIO_STREAM), nullptr, partial.Get());
                if (FAILED(hr)) {
                    partial->SetGUID(MF_MT_SUBTYPE, MFAudioFormat_PCM);
                    partial->SetUINT32(MF_MT_AUDIO_BITS_PER_SAMPLE, 16);
                    hr = reader->SetCurrentMediaType(static_cast<DWORD>(MF_SOURCE_READER_FIRST_AUDIO_STREAM), nullptr, partial.Get());
                    if (SUCCEEDED(hr)) usePcm16 = true;
                }
            }
            if (FAILED(hr)) {
                if (pflGen_.load() == myGen && !stopPfl_.load()) {
                    pflIsPlaying_.store(false);
                    pflActiveSlot_.store(-1);
                    pflPositionMs_.store(0);
                }
                continue;
            }

            uint32_t srcRate = 48000, srcCh = 2, srcBits = usePcm16 ? 16 : 32;
            ComPtr<IMFMediaType> actual;
            if (SUCCEEDED(reader->GetCurrentMediaType(static_cast<DWORD>(MF_SOURCE_READER_FIRST_AUDIO_STREAM), &actual)) && actual) {
                actual->GetUINT32(MF_MT_AUDIO_SAMPLES_PER_SECOND, &srcRate);
                actual->GetUINT32(MF_MT_AUDIO_NUM_CHANNELS, &srcCh);
                actual->GetUINT32(MF_MT_AUDIO_BITS_PER_SAMPLE, &srcBits);
            }
            if (srcRate == 0) srcRate = 48000;
            if (srcCh == 0) srcCh = 2;

            // Read duration (100ns units -> ms) for safe seek clamping
            int durMs = 0;
            PROPVARIANT durVar{};
            if (SUCCEEDED(reader->GetPresentationAttribute(static_cast<DWORD>(MF_SOURCE_READER_MEDIASOURCE), MF_PD_DURATION, &durVar))) {
                if (durVar.vt == VT_UI8) durMs = static_cast<int>(durVar.uhVal.QuadPart / 10000ULL);
                else if (durVar.vt == VT_I8) durMs = static_cast<int>(durVar.hVal.QuadPart / 10000LL);
                PropVariantClear(&durVar);
            }

            int initStartMs = std::max(0, cmd.startPositionMs);
            if (durMs > 100 && initStartMs >= durMs) initStartMs = 0;
            if (initStartMs > 0) {
                PROPVARIANT pos{};
                pos.vt = VT_I8;
                pos.hVal.QuadPart = static_cast<LONGLONG>(initStartMs) * 10000LL;
                if (FAILED(reader->SetCurrentPosition(GUID_NULL, pos))) {
                    initStartMs = 0;
                }
            }
            pflPositionMs_.store(initStartMs);

            FormatInfo decFmt{};
            decFmt.isFloat = !usePcm16;
            decFmt.bitsPerSample = static_cast<int>(srcBits);
            decFmt.channels = static_cast<int>(srcCh);
            decFmt.blockAlign = static_cast<int>(srcCh * (srcBits / 8));
            decFmt.sampleRate = srcRate;

            BYTE* initData = nullptr;
            if (SUCCEEDED(rc->GetBuffer(bufFrames, &initData)) && initData) {
                rc->ReleaseBuffer(bufFrames, AUDCLNT_BUFFERFLAGS_SILENT);
            }
            if (FAILED(client->Start())) {
                if (pflGen_.load() == myGen && !stopPfl_.load()) {
                    pflIsPlaying_.store(false);
                    pflActiveSlot_.store(-1);
                    pflPositionMs_.store(0);
                }
                continue;
            }

            const uint32_t outRate = monFmt.sampleRate > 0 ? monFmt.sampleRate : 48000;
            const size_t fadeInFrames = (static_cast<size_t>(outRate) * 20) / 1000;
            const float gainCoeff = 1.0f - std::exp(-1.0f / (0.015f * static_cast<float>(outRate)));
            float curPflGain = pflGain_.load();
            MusicEqProcessor eqPfl;
            uint32_t eqPflVer = eqVersion_.load() - 1;
            size_t fadeFramesDone = 0;
            size_t playedFrames = static_cast<size_t>((static_cast<uint64_t>(initStartMs) * static_cast<uint64_t>(outRate)) / 1000ULL);
            bool eof = false;
            pcmQueue.clear();
            size_t qReadFrames = 0;

            auto pumpDecode = [&](size_t needFrames) {
                while (!eof && ((pcmQueue.size() / kOutChannels) - qReadFrames) < needFrames &&
                       pflGen_.load() == myGen && !stopPfl_.load() && !pflWorkerExit_.load()) {
                    DWORD sIdx = 0, flags = 0;
                    LONGLONG ts = 0;
                    ComPtr<IMFSample> sample;
                    if (FAILED(reader->ReadSample(static_cast<DWORD>(MF_SOURCE_READER_FIRST_AUDIO_STREAM), 0, &sIdx, &flags, &ts, &sample))) {
                        eof = true;
                        break;
                    }
                    if (flags & MF_SOURCE_READERF_ENDOFSTREAM) {
                        eof = true;
                        break;
                    }
                    if (flags & MF_SOURCE_READERF_CURRENTMEDIATYPECHANGED) {
                        ComPtr<IMFMediaType> newActual;
                        if (SUCCEEDED(reader->GetCurrentMediaType(static_cast<DWORD>(MF_SOURCE_READER_FIRST_AUDIO_STREAM), &newActual)) && newActual) {
                            uint32_t nr = srcRate, nc = srcCh, nb = srcBits;
                            newActual->GetUINT32(MF_MT_AUDIO_SAMPLES_PER_SECOND, &nr);
                            newActual->GetUINT32(MF_MT_AUDIO_NUM_CHANNELS, &nc);
                            newActual->GetUINT32(MF_MT_AUDIO_BITS_PER_SAMPLE, &nb);
                            if (nr >= 8000 && nr <= 192000) srcRate = nr;
                            if (nc > 0) srcCh = nc;
                            if (nb > 0) srcBits = nb;
                            decFmt.channels = static_cast<int>(srcCh);
                            decFmt.bitsPerSample = static_cast<int>(srcBits);
                            decFmt.blockAlign = static_cast<int>(srcCh * (srcBits / 8));
                        }
                    }
                    if (!sample) continue;
                    ComPtr<IMFMediaBuffer> buf;
                    if (FAILED(sample->ConvertToContiguousBuffer(&buf)) || !buf) continue;
                    BYTE* data = nullptr; DWORD maxLen = 0, curLen = 0;
                    if (FAILED(buf->Lock(&data, &maxLen, &curLen)) || !data || curLen == 0) continue;
                    uint32_t frames = curLen / static_cast<uint32_t>(std::max(1, decFmt.blockAlign));
                    if (frames > 0) DecodeToStereoFloat(data, frames, decFmt, false, decoded);
                    else decoded.clear();
                    buf->Unlock();
                    if (decoded.empty()) continue;

                    const std::vector<float>* srcVec = &decoded;
                    if (srcRate != outRate) {
                        LinearResampleStereo(decoded, srcRate, outRate, resampled);
                        srcVec = &resampled;
                    }
                    if (qReadFrames > 0) {
                        size_t remSamples = pcmQueue.size() - qReadFrames * kOutChannels;
                        if (remSamples > 0) {
                            std::memmove(pcmQueue.data(), pcmQueue.data() + qReadFrames * kOutChannels, remSamples * sizeof(float));
                        }
                        pcmQueue.resize(remSamples);
                        qReadFrames = 0;
                    }
                    pcmQueue.insert(pcmQueue.end(), srcVec->begin(), srcVec->end());
                }
            };

            while (!stopPfl_.load() && !pflWorkerExit_.load() && pflGen_.load() == myGen) {
                WaitForSingleObject(evt, 20);
                if (stopPfl_.load() || pflWorkerExit_.load() || pflGen_.load() != myGen) break;

                int reqSeekMs = pflPendingSeekMs_.exchange(-1);
                if (reqSeekMs >= 0) {
                    if (durMs > 100 && reqSeekMs >= durMs) reqSeekMs = durMs - 50;
                    reqSeekMs = std::max(0, reqSeekMs);
                    PROPVARIANT spos{};
                    spos.vt = VT_I8;
                    spos.hVal.QuadPart = static_cast<LONGLONG>(reqSeekMs) * 10000LL;
                    if (SUCCEEDED(reader->SetCurrentPosition(GUID_NULL, spos))) {
                        pcmQueue.clear();
                        qReadFrames = 0;
                        eof = false;
                        playedFrames = static_cast<size_t>((static_cast<uint64_t>(reqSeekMs) * static_cast<uint64_t>(outRate)) / 1000ULL);
                        pflPositionMs_.store(reqSeekMs);
                        fadeFramesDone = 0;
                    }
                }

                UINT32 padding = 0;
                if (FAILED(client->GetCurrentPadding(&padding)) || padding >= bufFrames) continue;
                UINT32 frames = bufFrames - padding;
                pumpDecode(frames);

                size_t availFrames = (pcmQueue.size() / kOutChannels) - qReadFrames;
                if (availFrames == 0 && eof) {
                    Sleep(40); // Let final tail drain cleanly
                    break;
                }

                outBlock.resize(static_cast<size_t>(frames) * kOutChannels);
                size_t copyFrames = std::min<size_t>(frames, availFrames);
                for (size_t i = 0; i < copyFrames; ++i) {
                    float env = 1.0f;
                    if (fadeFramesDone < fadeInFrames) {
                        float t = static_cast<float>(fadeFramesDone) / static_cast<float>(std::max<size_t>(1, fadeInFrames));
                        env = t * t;
                        ++fadeFramesDone;
                    }
                    outBlock[i * 2] = pcmQueue[(qReadFrames + i) * 2] * env;
                    outBlock[i * 2 + 1] = pcmQueue[(qReadFrames + i) * 2 + 1] * env;
                }
                if (copyFrames > 0 && eqEnabled_.load()) {
                    uint32_t ver = eqVersion_.load();
                    if (ver != eqPflVer) {
                        float gains[kEqBandCount];
                        for (int b = 0; b < kEqBandCount; ++b) gains[b] = eqBandsDb_[b].load();
                        eqPfl.Configure(outRate, gains, eqPreampDb_.load(), eqStereoWidth_.load());
                        eqPflVer = ver;
                    }
                    eqPfl.ProcessStereo(outBlock.data(), copyFrames);
                }
                float targetG = pflGain_.load();
                for (size_t i = 0; i < copyFrames; ++i) {
                    curPflGain += (targetG - curPflGain) * gainCoeff;
                    outBlock[i * 2] = SoftLimit(outBlock[i * 2] * curPflGain, 0.90f, 0.99f);
                    outBlock[i * 2 + 1] = SoftLimit(outBlock[i * 2 + 1] * curPflGain, 0.90f, 0.99f);
                }
                if (copyFrames < frames) {
                    std::memset(outBlock.data() + copyFrames * 2, 0, (frames - copyFrames) * 2 * sizeof(float));
                }
                qReadFrames += copyFrames;
                playedFrames += copyFrames;

                BYTE* dst = nullptr;
                if (SUCCEEDED(rc->GetBuffer(frames, &dst)) && dst) {
                    if (copyFrames > 0) {
                        EncodeStereoFloatToFormat(outBlock.data(), frames, monFmt, dst);
                        rc->ReleaseBuffer(frames, 0);
                    } else {
                        rc->ReleaseBuffer(frames, AUDCLNT_BUFFERFLAGS_SILENT);
                    }
                }
                int posMs = static_cast<int>((static_cast<uint64_t>(playedFrames) * 1000ULL) / static_cast<uint64_t>(outRate));
                pflPositionMs_.store(posMs);
            }

            client->Stop();
            std::lock_guard<std::mutex> lk(pflCmdMutex_);
            if (!hasPendingPflCmd_ && pflGen_.load() == myGen && !pflWorkerExit_.load()) {
                pflIsPlaying_.store(false);
                pflActiveSlot_.store(-1);
                pflPositionMs_.store(0);
            }
        }
        MFShutdown();
    }

    void StopMusicThreadLocked() {
        stopMusic_.store(true);
        if (musicThread_.joinable()) musicThread_.join();
        stopMusic_.store(false);
    }

    void StartMusicThreadLocked(int mode, uint32_t pid, const std::wstring& loopbackId, uint32_t engineRate) {
        if (mode == 3) {
            // None
            lastMusicErrorHr_.store(S_OK);
            return;
        }
        stopMusic_.store(false);
        musicReadyEvent_.Reset(CreateEventW(nullptr, TRUE, FALSE, nullptr));
        musicThread_ = std::thread(&AudioEngine::MusicCaptureThreadProc, this, engineRate, mode, pid, loopbackId);
        WaitForSingleObject(musicReadyEvent_.Get(), 3000);
    }

    void RenderThreadProc(uint32_t engineRate) {
        ScopedCom com(COINIT_MULTITHREADED);
        DWORD taskIndex = 0;
        HANDLE mmcss = AvSetMmThreadCharacteristicsW(L"Pro Audio", &taskIndex);

        ComPtr<IMMDeviceEnumerator> enumerator;
        HRESULT hr = CoCreateInstance(__uuidof(MMDeviceEnumerator), nullptr, CLSCTX_ALL, IID_PPV_ARGS(&enumerator));
        if (FAILED(hr)) {
            renderStartHr_.store(hr);
            if (renderReadyEvent_.Get()) SetEvent(renderReadyEvent_.Get());
            if (mmcss) AvRevertMmThreadCharacteristics(mmcss);
            return;
        }

        ComPtr<IMMDevice> dev;
        hr = OpenDeviceByIdOrDefault(enumerator.Get(), eRender, outputDeviceId_.c_str(), dev);
        if (FAILED(hr)) {
            renderStartHr_.store(hr);
            if (renderReadyEvent_.Get()) SetEvent(renderReadyEvent_.Get());
            if (mmcss) AvRevertMmThreadCharacteristics(mmcss);
            return;
        }

        ComPtr<IAudioClient> client;
        hr = dev->Activate(__uuidof(IAudioClient), CLSCTX_ALL, nullptr, reinterpret_cast<void**>(client.GetAddressOf()));
        if (FAILED(hr)) {
            renderStartHr_.store(hr);
            if (renderReadyEvent_.Get()) SetEvent(renderReadyEvent_.Get());
            if (mmcss) AvRevertMmThreadCharacteristics(mmcss);
            return;
        }

        FormatInfo renderFmt{};
        WAVEFORMATEX desired = MakeStereoFloatFormat(engineRate);
        REFERENCE_TIME bufDur = 200000; // 20ms
        hr = client->Initialize(
            AUDCLNT_SHAREMODE_SHARED,
            AUDCLNT_STREAMFLAGS_EVENTCALLBACK | AUDCLNT_STREAMFLAGS_AUTOCONVERTPCM | AUDCLNT_STREAMFLAGS_SRC_DEFAULT_QUALITY,
            bufDur,
            0,
            &desired,
            nullptr);
        if (SUCCEEDED(hr)) {
            renderFmt = ParseWaveFormat(&desired);
        } else {
            WAVEFORMATEX* mixPtr = nullptr;
            hr = client->GetMixFormat(&mixPtr);
            if (SUCCEEDED(hr) && mixPtr) {
                ScopedTaskMem mg(mixPtr);
                hr = client->Initialize(
                    AUDCLNT_SHAREMODE_SHARED,
                    AUDCLNT_STREAMFLAGS_EVENTCALLBACK,
                    bufDur,
                    0,
                    mixPtr,
                    nullptr);
                if (SUCCEEDED(hr)) renderFmt = ParseWaveFormat(mixPtr);
            }
        }
        if (FAILED(hr)) {
            renderStartHr_.store(hr);
            if (renderReadyEvent_.Get()) SetEvent(renderReadyEvent_.Get());
            if (mmcss) AvRevertMmThreadCharacteristics(mmcss);
            return;
        }

        ScopedHandle evt(CreateEventW(nullptr, FALSE, FALSE, nullptr));
        hr = client->SetEventHandle(evt);
        if (FAILED(hr)) {
            renderStartHr_.store(hr);
            if (renderReadyEvent_.Get()) SetEvent(renderReadyEvent_.Get());
            if (mmcss) AvRevertMmThreadCharacteristics(mmcss);
            return;
        }

        UINT32 bufferFrameCount = 0;
        hr = client->GetBufferSize(&bufferFrameCount);
        if (FAILED(hr) || bufferFrameCount == 0) {
            renderStartHr_.store(FAILED(hr) ? hr : E_FAIL);
            if (renderReadyEvent_.Get()) SetEvent(renderReadyEvent_.Get());
            if (mmcss) AvRevertMmThreadCharacteristics(mmcss);
            return;
        }

        ComPtr<IAudioRenderClient> renderClient;
        hr = client->GetService(IID_PPV_ARGS(&renderClient));
        if (FAILED(hr)) {
            renderStartHr_.store(hr);
            if (renderReadyEvent_.Get()) SetEvent(renderReadyEvent_.Get());
            if (mmcss) AvRevertMmThreadCharacteristics(mmcss);
            return;
        }

        // Pre-fill initial buffer with silence
        BYTE* initData = nullptr;
        if (SUCCEEDED(renderClient->GetBuffer(bufferFrameCount, &initData)) && initData) {
            renderClient->ReleaseBuffer(bufferFrameCount, AUDCLNT_BUFFERFLAGS_SILENT);
        }

        hr = client->Start();
        renderStartHr_.store(hr);
        if (renderReadyEvent_.Get()) SetEvent(renderReadyEvent_.Get());
        if (FAILED(hr)) {
            if (mmcss) AvRevertMmThreadCharacteristics(mmcss);
            return;
        }

        const size_t maxBufFrames = (static_cast<size_t>(engineRate) * 60) / 1000;
        const size_t targetBufFrames = (static_cast<size_t>(engineRate) * 25) / 1000;
        const float sampleCoeff = 1.0f - std::exp(-1.0f / (0.015f * static_cast<float>(engineRate)));
        const float muteCoeff = 1.0f - std::exp(-1.0f / (0.006f * static_cast<float>(engineRate)));
        const float masterMuteStep = 1.0f / std::max(1.0f, 0.010f * static_cast<float>(engineRate));
        const float extCompCoeff = 1.0f - std::exp(-1.0f / (0.020f * static_cast<float>(engineRate)));
        float curExtComp = 1.0f;
        const float loopAirCoeff = 1.0f - std::exp(-1.0f / (0.015f * static_cast<float>(engineRate)));
        float curLoopToAir = loopbackToAir_.load() ? 1.0f : 0.0f;
        float curMicMuteFactor = 1.0f;
        float curMasterGain = masterGain_.load();
        float curMasterMute = masterMuted_.load() ? 0.0f : 1.0f;

        MicLookaheadExpander micExpander(engineRate);
        MicVoiceFxProcessor micFx(engineRate);
        VoiceDuckingProcessor duckProcessor(engineRate);
        BroadcastPeakLimiter peakLimiter(engineRate);
        DeckPauseEnvelope chEnv[2] = { DeckPauseEnvelope(engineRate), DeckPauseEnvelope(engineRate) };
        ChannelFadeState chFade[2];
        std::vector<float> chBuf;

        // Transparent wideband auto-loudness maximizer (music branch only; ZERO bass cut, ZERO EQ)
        const float boostAttackCoeff = 1.0f - std::exp(-1.0f / (0.020f * static_cast<float>(engineRate)));  // fast back-off on loud transients
        const float boostReleaseCoeff = 1.0f - std::exp(-1.0f / (0.400f * static_cast<float>(engineRate))); // smooth gentle makeup lift
        float curBoostGain = 1.0f;

        float curMicGain = 1.0f;
        float curMusicGain = 0.0f;
        float curDuckGain = 1.0f;

        std::vector<float> micBuf;
        std::vector<float> micFxMonBuf;
        std::vector<float> musicBuf;
        std::vector<float> deckBuf;
        std::vector<float> sfxBuf;
        std::vector<float> mixBuf;
        MusicEqProcessor eqMix;
        uint32_t eqMixVer = eqVersion_.load() - 1;

        while (!stopAll_.load()) {
            WaitForSingleObject(evt, 50);
            if (stopAll_.load()) break;

            UINT32 padding = 0;
            if (FAILED(client->GetCurrentPadding(&padding))) continue;
            if (padding >= bufferFrameCount) continue;
            UINT32 framesToWrite = bufferFrameCount - padding;

            micBuf.resize(static_cast<size_t>(framesToWrite) * kOutChannels);
            musicBuf.resize(static_cast<size_t>(framesToWrite) * kOutChannels);
            deckBuf.resize(static_cast<size_t>(framesToWrite) * kOutChannels);
            sfxBuf.resize(static_cast<size_t>(framesToWrite) * kOutChannels);
            mixBuf.resize(static_cast<size_t>(framesToWrite) * kOutChannels);

            micRing_.PopWithDriftTrim(micBuf.data(), framesToWrite, maxBufFrames, targetBufFrames);
            musicRing_.PopWithDriftTrim(musicBuf.data(), framesToWrite, maxBufFrames, targetBufFrames);

            // Smooth inverse gain compensation for external loopback when local monitor lowers its session volume
            float rawExtComp = externalCompGain_.load();
            float maxSafeComp = musicCapIsFloat_.load() ? 2600.0f : 25.0f;
            float targetExtComp = std::max(1.0f, std::min(maxSafeComp, rawExtComp));
            if (targetExtComp > 1.001f || curExtComp > 1.001f) {
                for (UINT32 i = 0; i < framesToWrite; ++i) {
                    curExtComp += (targetExtComp - curExtComp) * extCompCoeff;
                    musicBuf[static_cast<size_t>(i) * 2] *= curExtComp;
                    musicBuf[static_cast<size_t>(i) * 2 + 1] *= curExtComp;
                }
                if (std::fabs(targetExtComp - curExtComp) < 1e-4f) {
                    curExtComp = targetExtComp;
                }
            }

            // Smooth 15ms PFL gate on external loopback bus ONLY (built-in deck/SFX/mic remain live on air)
            float targetLoopAir = loopbackToAir_.load() ? 1.0f : 0.0f;
            if (targetLoopAir == 0.0f && curLoopToAir == 0.0f) {
                std::fill(musicBuf.begin(), musicBuf.end(), 0.0f);
            } else if (targetLoopAir < 0.9999f || curLoopToAir < 0.9999f) {
                for (UINT32 i = 0; i < framesToWrite; ++i) {
                    curLoopToAir += (targetLoopAir - curLoopToAir) * loopAirCoeff;
                    musicBuf[static_cast<size_t>(i) * 2] *= curLoopToAir;
                    musicBuf[static_cast<size_t>(i) * 2 + 1] *= curLoopToAir;
                }
                if (std::fabs(targetLoopAir - curLoopToAir) < 1e-5f) {
                    curLoopToAir = targetLoopAir;
                }
            }

            int aIdx = activeDeckIdx_.load();
            bool paused = deckPaused_.load();
            bool wantAutoPause = decks_[aIdx].isPlaying.load() && (decks_[aIdx].activeSlot.load() != -2) && !paused && duckProcessor.ShouldAutoPauseDeck();
            bool prevAutoPause = deckDuckAutoPaused_.exchange(wantAutoPause);
            if (prevAutoPause != wantAutoPause) {
                decks_[aIdx].cmdCv.notify_one();
            }

            std::fill(deckBuf.begin(), deckBuf.end(), 0.0f);
            chBuf.resize(static_cast<size_t>(framesToWrite) * kOutChannels);
            for (int c = 0; c < 2; ++c) {
                DeckChannel& ch = decks_[c];
                bool isActiveCh = (c == aIdx);
                uint64_t chGen = ch.gen.load();
                uint64_t chFadeGen = ch.fadeGen.load();
                int chSlot = ch.activeSlot.load();
                chEnv[c].SyncGeneration(chGen, chSlot == -2);
                chFade[c].Sync(chFadeGen, ch.fadeType.load(), ch.fadeDurationMs.load(), engineRate);
                bool wantPlay = ch.isPlaying.load() && (!isActiveCh || (!paused && !wantAutoPause));
                bool needPop = chEnv[c].NeedsPop(wantPlay);
                bool needOut = chEnv[c].NeedsOutput(wantPlay);
                if (!needPop && !needOut) continue;

                size_t popped = needPop ? ch.mixRing.Pop(chBuf.data(), framesToWrite) : 0;
                float targetTg = ch.trackGain.load();
                bool fadeFinished = false;
                for (UINT32 i = 0; i < framesToWrite; ++i) {
                    bool hasAudioSample = needPop && (i < popped);
                    float dl = hasAudioSample ? chBuf[static_cast<size_t>(i) * 2] : 0.0f;
                    float dr = hasAudioSample ? chBuf[static_cast<size_t>(i) * 2 + 1] : 0.0f;
                    chEnv[c].ProcessFrame(wantPlay, hasAudioSample, dl, dr);
                    chFade[c].curTrackGain += (targetTg - chFade[c].curTrackGain) * sampleCoeff;
                    float fg = 1.0f;
                    if (chFade[c].NextFadeGain(fg, hasAudioSample, wantPlay)) fadeFinished = true;
                    float g = chFade[c].curTrackGain * fg;
                    deckBuf[static_cast<size_t>(i) * 2] += dl * g;
                    deckBuf[static_cast<size_t>(i) * 2 + 1] += dr * g;
                }
                if (fadeFinished) {
                    chEnv[c].ResetSilent();
                    bool stillSameGen = false;
                    {
                        std::lock_guard<std::mutex> cg(ch.cmdMutex);
                        if (ch.gen.load() == chGen && ch.fadeGen.load() == chFadeGen) {
                            stillSameGen = true;
                            ch.stopFlag.store(true);
                            ch.isPlaying.store(false);
                            ch.activeSlot.store(-1);
                            ch.positionMs.store(0);
                            ch.durationMs.store(0);
                        }
                    }
                    if (stillSameGen) {
                        // Keep ch.fadeType latched (do NOT reset to 0) so chFade/chMonFade stay at 0.0f until next fadeGen
                        ch.cmdCv.notify_one();
                        if (isActiveCh && deckFadingOut_.load()) {
                            deckFadingOut_.store(false);
                        }
                    }
                }
            }

            bool hasSfx = sfxEngine_.RenderBlock(sfxBuf.data(), framesToWrite, engineRate);
            if (hasSfx) {
                sfxMonRing_.Push(sfxBuf.data(), framesToWrite);
            }

            float deckBlockPeak = 0.0f;
            for (UINT32 i = 0; i < framesToWrite; ++i) {
                float dl = deckBuf[static_cast<size_t>(i) * 2];
                float dr = deckBuf[static_cast<size_t>(i) * 2 + 1];
                deckBlockPeak = std::max(deckBlockPeak, std::max(std::fabs(dl), std::fabs(dr)));
                musicBuf[static_cast<size_t>(i) * 2] += dl;
                musicBuf[static_cast<size_t>(i) * 2 + 1] += dr;
            }
            float decayPre = std::exp(-static_cast<float>(framesToWrite) / (0.120f * static_cast<float>(engineRate)));
            deckLevel_.store(SmoothPeak(deckLevel_.load(), std::min(1.0f, deckBlockPeak), decayPre));

            if (eqEnabled_.load()) {
                uint32_t ver = eqVersion_.load();
                if (ver != eqMixVer) {
                    float gains[kEqBandCount];
                    for (int b = 0; b < kEqBandCount; ++b) gains[b] = eqBandsDb_[b].load();
                    eqMix.Configure(engineRate, gains, eqPreampDb_.load(), eqStereoWidth_.load());
                    eqMixVer = ver;
                }
                eqMix.ProcessStereo(musicBuf.data(), framesToWrite);
            }

            int mode = mixMode_.load();
            bool coughMuted = micMuted_.load();
            bool masterMuted = masterMuted_.load();
            float targetMasterGain = masterGain_.load();
            float targetMasterMute = masterMuted ? 0.0f : 1.0f;
            float targetMicMuteFactor = coughMuted ? 0.0f : 1.0f;
            float configuredMicGain = micGain_.load();
            float targetMicGain = (mode == 2) ? 0.0f : configuredMicGain;
            float targetMusicGain = (mode == 0) ? 0.0f : musicGain_.load();
            bool duckEnabledGlobal = duckingEnabled_.load();
            float duckAmount = duckingAmount_.load();
            float duckThresh = duckingThreshold_.load();
            bool gateEnabled = noiseGateEnabled_.load();
            float gateStrength = noiseGateStrength_.load();
            bool musicBoost = musicBoostEnabled_.load();
            bool limOn = limiterEnabled_.load();
            float limThreshDb = limiterThreshDb_.load();
            const float safetyThresh = 0.92f;
            const float safetyCeiling = 0.99f;

            // Compute undelayed mic RMS (6ms lookahead head start for ducking) and raw music RMS
            double micSumSq = 0.0;
            double musicSumSq = 0.0;
            for (UINT32 i = 0; i < framesToWrite; ++i) {
                float ml = micBuf[static_cast<size_t>(i) * 2];
                float mr = micBuf[static_cast<size_t>(i) * 2 + 1];
                float slRaw = musicBuf[static_cast<size_t>(i) * 2];
                float srRaw = musicBuf[static_cast<size_t>(i) * 2 + 1];
                micSumSq += static_cast<double>(ml * ml + mr * mr);
                musicSumSq += static_cast<double>(slRaw * slRaw + srRaw * srRaw);
            }
            float micRms = std::sqrt(static_cast<float>(micSumSq / std::max<double>(1.0, static_cast<double>(framesToWrite) * 2.0)));
            float musicRms = std::sqrt(static_cast<float>(musicSumSq / std::max<double>(1.0, static_cast<double>(framesToWrite) * 2.0)));

            float targetBoostGain = 1.0f;
            if (musicBoost && musicRms > 0.0015f) {
                // Target strong broadcast RMS (0.36) with up to +20dB (10x) makeup boost
                targetBoostGain = std::max(1.0f, std::min(10.0f, 0.36f / musicRms));
            }

            // Continuous ducking sidechain across ALL modes (0, 1, 2) using configuredMicGain
            // When cough key, master mute, or mic gain == 0% is active, suppress ducking sidechain immediately
            bool suppressDuckSidechain = coughMuted || masterMuted || (configuredMicGain <= 0.001f);
            duckProcessor.BeginBlock(
                mode,
                duckEnabledGlobal,
                duckAmount,
                duckThresh,
                duckHoldMs_.load(),
                duckReleaseMs_.load(),
                suppressDuckSidechain ? 0.0f : micRms,
                suppressDuckSidechain ? 0.0f : configuredMicGain,
                suppressDuckSidechain ? false : (!gateEnabled || micExpander.IsVoiceOpen() || micRms >= micExpander.OpenThreshold()),
                framesToWrite);

            int fxPreset = micFxPreset_.load();
            float fxIntensity = micFxIntensity_.load();
            bool pushMicMon = monitorMicEnabled_.load();
            if (pushMicMon) {
                micFxMonBuf.resize(static_cast<size_t>(framesToWrite) * kOutChannels);
            }

            float micBlockPeakOut = 0.0f;
            float outBlockPeak = 0.0f;
            float musicBlockPeakOut = 0.0f;
            for (UINT32 i = 0; i < framesToWrite; ++i) {
                curMicGain += (targetMicGain - curMicGain) * sampleCoeff;
                curMicMuteFactor += (targetMicMuteFactor - curMicMuteFactor) * muteCoeff;
                curMusicGain += (targetMusicGain - curMusicGain) * sampleCoeff;
                curMasterGain += (targetMasterGain - curMasterGain) * sampleCoeff;
                if (targetMasterMute < curMasterMute) {
                    curMasterMute = std::max(targetMasterMute, curMasterMute - masterMuteStep);
                } else if (targetMasterMute > curMasterMute) {
                    curMasterMute = std::min(targetMasterMute, curMasterMute + masterMuteStep);
                }
                curDuckGain = duckProcessor.NextSampleGain();
                float boostCoeff = (targetBoostGain < curBoostGain) ? boostAttackCoeff : boostReleaseCoeff;
                curBoostGain += (targetBoostGain - curBoostGain) * boostCoeff;

                float rawSl = musicBuf[static_cast<size_t>(i) * 2];
                float rawSr = musicBuf[static_cast<size_t>(i) * 2 + 1];

                float gatedMl = 0.0f, gatedMr = 0.0f;
                micExpander.ProcessSample(
                    micBuf[static_cast<size_t>(i) * 2],
                    micBuf[static_cast<size_t>(i) * 2 + 1],
                    gateEnabled,
                    gateStrength,
                    gatedMl,
                    gatedMr);

                // Smoothly mute before AND after FX so coughing neither triggers reverb tails nor leaks
                float muteInL = gatedMl * curMicMuteFactor;
                float muteInR = gatedMr * curMicMuteFactor;
                float fxMl = 0.0f, fxMr = 0.0f;
                micFx.ProcessSample(muteInL, muteInR, fxPreset, fxIntensity, fxMl, fxMr);
                fxMl *= curMicMuteFactor;
                fxMr *= curMicMuteFactor;

                if (pushMicMon) {
                    micFxMonBuf[static_cast<size_t>(i) * 2] = fxMl;
                    micFxMonBuf[static_cast<size_t>(i) * 2 + 1] = fxMr;
                }

                float ml = fxMl * curMicGain;
                float mr = fxMr * curMicGain;
                float sfxL = hasSfx ? sfxBuf[static_cast<size_t>(i) * 2] : 0.0f;
                float sfxR = hasSfx ? sfxBuf[static_cast<size_t>(i) * 2 + 1] : 0.0f;
                float sl = rawSl * curBoostGain * curMusicGain * curDuckGain;
                float sr = rawSr * curBoostGain * curMusicGain * curDuckGain;

                micBlockPeakOut = std::max(micBlockPeakOut, std::max(std::fabs(ml), std::fabs(mr)) * curMasterMute);
                musicBlockPeakOut = std::max(musicBlockPeakOut, std::max(std::fabs(sl + sfxL), std::fabs(sr + sfxR)) * curMasterMute);

                float busL = (ml + sl + sfxL) * curMasterGain;
                float busR = (mr + sr + sfxR) * curMasterGain;
                float ol = 0.0f, or_ = 0.0f;
                if (limOn) {
                    peakLimiter.ProcessSample(busL, busR, limThreshDb, ol, or_);
                } else {
                    ol = SoftLimit(busL, safetyThresh, safetyCeiling);
                    or_ = SoftLimit(busR, safetyThresh, safetyCeiling);
                }
                ol *= curMasterMute;
                or_ *= curMasterMute;
                mixBuf[static_cast<size_t>(i) * 2] = ol;
                mixBuf[static_cast<size_t>(i) * 2 + 1] = or_;
                outBlockPeak = std::max(outBlockPeak, std::max(std::fabs(ol), std::fabs(or_)));
            }

            if (pushMicMon) {
                micMonRing_.Push(micFxMonBuf.data(), framesToWrite);
            }
            if (recActive_.load()) {
                recRing_.Push(mixBuf.data(), framesToWrite);
                if (recEvent_.Get()) SetEvent(recEvent_.Get());
            }

            isDuckingActive_.store(duckProcessor.IsDuckingActive());

            BYTE* dst = nullptr;
            if (SUCCEEDED(renderClient->GetBuffer(framesToWrite, &dst)) && dst) {
                EncodeStereoFloatToFormat(mixBuf.data(), framesToWrite, renderFmt, dst);
                renderClient->ReleaseBuffer(framesToWrite, 0);
            }

            float decay = std::exp(-static_cast<float>(framesToWrite) / (0.120f * static_cast<float>(engineRate)));
            currentDuckGain_.store(curDuckGain);
            micLevel_.store(SmoothPeak(micLevel_.load(), std::min(1.0f, micBlockPeakOut), decay));
            musicLevel_.store(SmoothPeak(musicLevel_.load(), std::min(1.0f, musicBlockPeakOut), decay));
            outputLevel_.store(SmoothPeak(outputLevel_.load(), std::min(1.0f, outBlockPeak), decay));
            renderCallbacks_.fetch_add(1);
        }

        client->Stop();
        if (mmcss) AvRevertMmThreadCharacteristics(mmcss);
    }

    void MicCaptureThreadProc(uint32_t engineRate, std::wstring deviceId) {
        ScopedCom com(COINIT_MULTITHREADED);
        ComPtr<IMMDeviceEnumerator> enumerator;
        HRESULT hr = CoCreateInstance(__uuidof(MMDeviceEnumerator), nullptr, CLSCTX_ALL, IID_PPV_ARGS(&enumerator));
        if (FAILED(hr)) {
            micStartHr_.store(hr);
            if (micReadyEvent_.Get()) SetEvent(micReadyEvent_.Get());
            return;
        }

        ComPtr<IMMDevice> dev;
        hr = OpenDeviceByIdOrDefault(enumerator.Get(), eCapture, deviceId.c_str(), dev);
        if (FAILED(hr)) {
            micStartHr_.store(hr);
            if (micReadyEvent_.Get()) SetEvent(micReadyEvent_.Get());
            return;
        }

        ComPtr<IAudioClient> client;
        hr = dev->Activate(__uuidof(IAudioClient), CLSCTX_ALL, nullptr, reinterpret_cast<void**>(client.GetAddressOf()));
        if (FAILED(hr)) {
            micStartHr_.store(hr);
            if (micReadyEvent_.Get()) SetEvent(micReadyEvent_.Get());
            return;
        }

        FormatInfo capFmt{};
        WAVEFORMATEX desired = MakeStereoFloatFormat(engineRate);
        REFERENCE_TIME bufDur = 200000;
        hr = client->Initialize(
            AUDCLNT_SHAREMODE_SHARED,
            AUDCLNT_STREAMFLAGS_EVENTCALLBACK | AUDCLNT_STREAMFLAGS_AUTOCONVERTPCM | AUDCLNT_STREAMFLAGS_SRC_DEFAULT_QUALITY,
            bufDur,
            0,
            &desired,
            nullptr);
        if (SUCCEEDED(hr)) {
            capFmt = ParseWaveFormat(&desired);
        } else {
            WAVEFORMATEX* mixPtr = nullptr;
            hr = client->GetMixFormat(&mixPtr);
            if (SUCCEEDED(hr) && mixPtr) {
                ScopedTaskMem mg(mixPtr);
                hr = client->Initialize(
                    AUDCLNT_SHAREMODE_SHARED,
                    AUDCLNT_STREAMFLAGS_EVENTCALLBACK,
                    bufDur,
                    0,
                    mixPtr,
                    nullptr);
                if (SUCCEEDED(hr)) capFmt = ParseWaveFormat(mixPtr);
            }
        }
        if (FAILED(hr)) {
            micStartHr_.store(hr);
            if (micReadyEvent_.Get()) SetEvent(micReadyEvent_.Get());
            return;
        }

        ScopedHandle evt(CreateEventW(nullptr, FALSE, FALSE, nullptr));
        hr = client->SetEventHandle(evt);
        if (FAILED(hr)) {
            micStartHr_.store(hr);
            if (micReadyEvent_.Get()) SetEvent(micReadyEvent_.Get());
            return;
        }

        ComPtr<IAudioCaptureClient> captureClient;
        hr = client->GetService(IID_PPV_ARGS(&captureClient));
        if (FAILED(hr)) {
            micStartHr_.store(hr);
            if (micReadyEvent_.Get()) SetEvent(micReadyEvent_.Get());
            return;
        }

        hr = client->Start();
        micStartHr_.store(hr);
        if (micReadyEvent_.Get()) SetEvent(micReadyEvent_.Get());
        if (FAILED(hr)) return;

        std::vector<float> decoded;
        std::vector<float> resampled;

        while (!stopAll_.load()) {
            WaitForSingleObject(evt, 50);
            if (stopAll_.load()) break;

            UINT32 packetLen = 0;
            while (!stopAll_.load() && SUCCEEDED(captureClient->GetNextPacketSize(&packetLen)) && packetLen > 0) {
                BYTE* data = nullptr;
                UINT32 frames = 0;
                DWORD flags = 0;
                if (FAILED(captureClient->GetBuffer(&data, &frames, &flags, nullptr, nullptr))) break;

                bool silent = (flags & AUDCLNT_BUFFERFLAGS_SILENT) != 0;
                DecodeToStereoFloat(data, frames, capFmt, silent, decoded);
                captureClient->ReleaseBuffer(frames);

                if (capFmt.sampleRate != engineRate) {
                    LinearResampleStereo(decoded, capFmt.sampleRate, engineRate, resampled);
                    micRing_.Push(resampled.data(), resampled.size() / kOutChannels);
                } else {
                    micRing_.Push(decoded.data(), decoded.size() / kOutChannels);
                }
                micPackets_.fetch_add(1);
            }
        }

        client->Stop();
    }

    void MusicCaptureThreadProc(uint32_t engineRate, int mode, uint32_t targetPid, std::wstring loopbackId) {
        ScopedCom com(COINIT_MULTITHREADED);
        ComPtr<IAudioClient> client;
        FormatInfo capFmt{};
        HRESULT hr = E_FAIL;

        if (mode == 0 || mode == 1) {
            // Process loopback (0 = include target PID tree, 1 = exclude target PID tree)
            if (targetPid == 0) {
                lastMusicErrorHr_.store(E_INVALIDARG);
                if (musicReadyEvent_.Get()) SetEvent(musicReadyEvent_.Get());
                return;
            }
            bool exclude = (mode == 1);
            hr = ActivateProcessLoopbackClient(targetPid, exclude, client);
            if (SUCCEEDED(hr) && client) {
                WAVEFORMATEX desired = MakeStereoFloatFormat(engineRate);
                hr = client->Initialize(
                    AUDCLNT_SHAREMODE_SHARED,
                    AUDCLNT_STREAMFLAGS_LOOPBACK | AUDCLNT_STREAMFLAGS_EVENTCALLBACK,
                    200000,
                    0,
                    &desired,
                    nullptr);
                if (SUCCEEDED(hr)) {
                    capFmt = ParseWaveFormat(&desired);
                } else if (hr == AUDCLNT_E_UNSUPPORTED_FORMAT) {
                    WAVEFORMATEX pcm = MakeStereoPcm16Format(engineRate);
                    hr = client->Initialize(
                        AUDCLNT_SHAREMODE_SHARED,
                        AUDCLNT_STREAMFLAGS_LOOPBACK | AUDCLNT_STREAMFLAGS_EVENTCALLBACK,
                        200000,
                        0,
                        &pcm,
                        nullptr);
                    if (SUCCEEDED(hr)) capFmt = ParseWaveFormat(&pcm);
                }
            }
        } else if (mode == 2) {
            // Device loopback
            ComPtr<IMMDeviceEnumerator> enumerator;
            hr = CoCreateInstance(__uuidof(MMDeviceEnumerator), nullptr, CLSCTX_ALL, IID_PPV_ARGS(&enumerator));
            if (SUCCEEDED(hr)) {
                ComPtr<IMMDevice> dev;
                hr = OpenDeviceByIdOrDefault(enumerator.Get(), eRender, loopbackId.c_str(), dev);
                if (SUCCEEDED(hr)) {
                    hr = dev->Activate(__uuidof(IAudioClient), CLSCTX_ALL, nullptr, reinterpret_cast<void**>(client.GetAddressOf()));
                }
            }
            if (SUCCEEDED(hr) && client) {
                WAVEFORMATEX desired = MakeStereoFloatFormat(engineRate);
                hr = client->Initialize(
                    AUDCLNT_SHAREMODE_SHARED,
                    AUDCLNT_STREAMFLAGS_LOOPBACK | AUDCLNT_STREAMFLAGS_EVENTCALLBACK | AUDCLNT_STREAMFLAGS_AUTOCONVERTPCM | AUDCLNT_STREAMFLAGS_SRC_DEFAULT_QUALITY,
                    200000,
                    0,
                    &desired,
                    nullptr);
                if (SUCCEEDED(hr)) {
                    capFmt = ParseWaveFormat(&desired);
                } else {
                    WAVEFORMATEX* mixPtr = nullptr;
                    hr = client->GetMixFormat(&mixPtr);
                    if (SUCCEEDED(hr) && mixPtr) {
                        ScopedTaskMem mg(mixPtr);
                        hr = client->Initialize(
                            AUDCLNT_SHAREMODE_SHARED,
                            AUDCLNT_STREAMFLAGS_LOOPBACK | AUDCLNT_STREAMFLAGS_EVENTCALLBACK,
                            200000,
                            0,
                            mixPtr,
                            nullptr);
                        if (SUCCEEDED(hr)) capFmt = ParseWaveFormat(mixPtr);
                    }
                }
            }
        }

        if (FAILED(hr) || !client) {
            lastMusicErrorHr_.store(FAILED(hr) ? hr : E_FAIL);
            if (musicReadyEvent_.Get()) SetEvent(musicReadyEvent_.Get());
            return;
        }

        ScopedHandle evt(CreateEventW(nullptr, FALSE, FALSE, nullptr));
        hr = client->SetEventHandle(evt);
        if (FAILED(hr)) {
            lastMusicErrorHr_.store(hr);
            if (musicReadyEvent_.Get()) SetEvent(musicReadyEvent_.Get());
            return;
        }

        ComPtr<IAudioCaptureClient> captureClient;
        hr = client->GetService(IID_PPV_ARGS(&captureClient));
        if (FAILED(hr)) {
            lastMusicErrorHr_.store(hr);
            if (musicReadyEvent_.Get()) SetEvent(musicReadyEvent_.Get());
            return;
        }

        musicCapIsFloat_.store(capFmt.isFloat);
        hr = client->Start();
        lastMusicErrorHr_.store(hr);
        if (musicReadyEvent_.Get()) SetEvent(musicReadyEvent_.Get());
        if (FAILED(hr)) return;

        std::vector<float> decoded;
        std::vector<float> resampled;

        while (!stopAll_.load() && !stopMusic_.load()) {
            WaitForSingleObject(evt, 50);
            if (stopAll_.load() || stopMusic_.load()) break;

            UINT32 packetLen = 0;
            while (!stopAll_.load() && !stopMusic_.load() &&
                   SUCCEEDED(captureClient->GetNextPacketSize(&packetLen)) && packetLen > 0) {
                BYTE* data = nullptr;
                UINT32 frames = 0;
                DWORD flags = 0;
                if (FAILED(captureClient->GetBuffer(&data, &frames, &flags, nullptr, nullptr))) break;

                bool silent = (flags & AUDCLNT_BUFFERFLAGS_SILENT) != 0;
                DecodeToStereoFloat(data, frames, capFmt, silent, decoded);
                captureClient->ReleaseBuffer(frames);

                if (capFmt.sampleRate != engineRate) {
                    LinearResampleStereo(decoded, capFmt.sampleRate, engineRate, resampled);
                    musicRing_.Push(resampled.data(), resampled.size() / kOutChannels);
                } else {
                    musicRing_.Push(decoded.data(), decoded.size() / kOutChannels);
                }
                musicPackets_.fetch_add(1);
            }
        }

        client->Stop();
    }

    void MonitorThreadProc(uint32_t engineRate, std::wstring deviceId) {
        ScopedCom com(COINIT_MULTITHREADED);
        DWORD taskIndex = 0;
        HANDLE mmcss = AvSetMmThreadCharacteristicsW(L"Pro Audio", &taskIndex);

        ComPtr<IMMDeviceEnumerator> enumerator;
        if (FAILED(CoCreateInstance(__uuidof(MMDeviceEnumerator), nullptr, CLSCTX_ALL, IID_PPV_ARGS(&enumerator)))) {
            if (mmcss) AvRevertMmThreadCharacteristics(mmcss);
            return;
        }
        ComPtr<IMMDevice> dev;
        if (FAILED(OpenDeviceByIdOrDefault(enumerator.Get(), eRender, deviceId.c_str(), dev)) || !dev) {
            if (mmcss) AvRevertMmThreadCharacteristics(mmcss);
            return;
        }
        ComPtr<IAudioClient> client;
        if (FAILED(dev->Activate(__uuidof(IAudioClient), CLSCTX_ALL, nullptr, reinterpret_cast<void**>(client.GetAddressOf())))) {
            if (mmcss) AvRevertMmThreadCharacteristics(mmcss);
            return;
        }

        FormatInfo monFmt{};
        WAVEFORMATEX desired = MakeStereoFloatFormat(engineRate);
        REFERENCE_TIME bufDur = 250000;
        HRESULT hr = client->Initialize(
            AUDCLNT_SHAREMODE_SHARED,
            AUDCLNT_STREAMFLAGS_EVENTCALLBACK | AUDCLNT_STREAMFLAGS_AUTOCONVERTPCM | AUDCLNT_STREAMFLAGS_SRC_DEFAULT_QUALITY,
            bufDur, 0, &desired, nullptr);
        if (SUCCEEDED(hr)) {
            monFmt = ParseWaveFormat(&desired);
        } else {
            WAVEFORMATEX* mixPtr = nullptr;
            if (SUCCEEDED(client->GetMixFormat(&mixPtr)) && mixPtr) {
                ScopedTaskMem mg(mixPtr);
                hr = client->Initialize(AUDCLNT_SHAREMODE_SHARED, AUDCLNT_STREAMFLAGS_EVENTCALLBACK, bufDur, 0, mixPtr, nullptr);
                if (SUCCEEDED(hr)) monFmt = ParseWaveFormat(mixPtr);
            }
        }
        if (FAILED(hr)) {
            if (mmcss) AvRevertMmThreadCharacteristics(mmcss);
            return;
        }

        ScopedHandle evt(CreateEventW(nullptr, FALSE, FALSE, nullptr));
        if (FAILED(client->SetEventHandle(evt))) {
            if (mmcss) AvRevertMmThreadCharacteristics(mmcss);
            return;
        }
        UINT32 bufFrames = 0;
        if (FAILED(client->GetBufferSize(&bufFrames)) || bufFrames == 0) {
            if (mmcss) AvRevertMmThreadCharacteristics(mmcss);
            return;
        }
        ComPtr<IAudioRenderClient> rc;
        if (FAILED(client->GetService(IID_PPV_ARGS(&rc)))) {
            if (mmcss) AvRevertMmThreadCharacteristics(mmcss);
            return;
        }
        BYTE* initData = nullptr;
        if (SUCCEEDED(rc->GetBuffer(bufFrames, &initData)) && initData) {
            rc->ReleaseBuffer(bufFrames, AUDCLNT_BUFFERFLAGS_SILENT);
        }
        if (FAILED(client->Start())) {
            if (mmcss) AvRevertMmThreadCharacteristics(mmcss);
            return;
        }

        const size_t deckMaxBuf = (static_cast<size_t>(engineRate) * 1200) / 1000;
        const size_t deckTargetBuf = (static_cast<size_t>(engineRate) * 250) / 1000;
        const size_t micMonMaxBuf = (static_cast<size_t>(engineRate) * 35) / 1000;
        const size_t micMonTargetBuf = (static_cast<size_t>(engineRate) * 15) / 1000;
        const float gainCoeff = 1.0f - std::exp(-1.0f / (0.015f * static_cast<float>(engineRate)));
        const float monMuteStep = 1.0f / std::max(1.0f, 0.010f * static_cast<float>(engineRate));
        float curGain = monitorGain_.load();
        float curMonMasterMute = masterMuted_.load() ? 0.0f : 1.0f;
        std::vector<float> monBuf;
        std::vector<float> chMonBuf;
        std::vector<float> micMonBuf;
        std::vector<float> sfxMonBuf;
        MusicEqProcessor eqMon;
        DeckPauseEnvelope chMonEnv[2] = { DeckPauseEnvelope(engineRate), DeckPauseEnvelope(engineRate) };
        ChannelFadeState chMonFade[2];
        uint32_t eqMonVer = eqVersion_.load() - 1;

        while (!stopAll_.load() && !stopMonitor_.load()) {
            WaitForSingleObject(evt, 50);
            if (stopAll_.load() || stopMonitor_.load()) break;
            UINT32 padding = 0;
            if (FAILED(client->GetCurrentPadding(&padding)) || padding >= bufFrames) continue;
            UINT32 frames = bufFrames - padding;
            monBuf.resize(static_cast<size_t>(frames) * kOutChannels);
            chMonBuf.resize(static_cast<size_t>(frames) * kOutChannels);
            std::fill(monBuf.begin(), monBuf.end(), 0.0f);

            int aIdx = activeDeckIdx_.load();
            bool monPaused = deckPaused_.load() || deckDuckAutoPaused_.load();
            bool monNeedEq = false;
            for (int c = 0; c < 2; ++c) {
                DeckChannel& ch = decks_[c];
                bool isActiveCh = (c == aIdx);
                uint64_t chGen = ch.gen.load();
                int chSlot = ch.activeSlot.load();
                chMonEnv[c].SyncGeneration(chGen, chSlot == -2);
                chMonFade[c].Sync(ch.fadeGen.load(), ch.fadeType.load(), ch.fadeDurationMs.load(), engineRate);
                bool wantPlay = ch.isPlaying.load() && (!isActiveCh || !monPaused);
                bool needPop = chMonEnv[c].NeedsPop(wantPlay);
                bool needOut = chMonEnv[c].NeedsOutput(wantPlay);
                if (!needPop && !needOut) continue;
                monNeedEq = true;

                size_t popped = needPop
                    ? ch.monRing.PopWithDriftTrim(chMonBuf.data(), frames, deckMaxBuf, deckTargetBuf)
                    : 0;
                float targetTg = ch.trackGain.load();
                for (UINT32 i = 0; i < frames; ++i) {
                    bool hasAudioSample = needPop && (i < popped);
                    float ml0 = hasAudioSample ? chMonBuf[static_cast<size_t>(i) * 2] : 0.0f;
                    float mr0 = hasAudioSample ? chMonBuf[static_cast<size_t>(i) * 2 + 1] : 0.0f;
                    chMonEnv[c].ProcessFrame(wantPlay, hasAudioSample, ml0, mr0);
                    chMonFade[c].curTrackGain += (targetTg - chMonFade[c].curTrackGain) * gainCoeff;
                    float fg = 1.0f;
                    chMonFade[c].NextFadeGain(fg, hasAudioSample, wantPlay);
                    float g = chMonFade[c].curTrackGain * fg;
                    monBuf[static_cast<size_t>(i) * 2] += ml0 * g;
                    monBuf[static_cast<size_t>(i) * 2 + 1] += mr0 * g;
                }
            }

            if (eqEnabled_.load() && monNeedEq) {
                uint32_t ver = eqVersion_.load();
                if (ver != eqMonVer) {
                    float gains[kEqBandCount];
                    for (int b = 0; b < kEqBandCount; ++b) gains[b] = eqBandsDb_[b].load();
                    eqMon.Configure(engineRate, gains, eqPreampDb_.load(), eqStereoWidth_.load());
                    eqMonVer = ver;
                }
                eqMon.ProcessStereo(monBuf.data(), frames);
            }

            bool micMon = monitorMicEnabled_.load();
            if (micMon) {
                micMonBuf.resize(static_cast<size_t>(frames) * kOutChannels);
                micMonRing_.PopWithDriftTrim(micMonBuf.data(), frames, micMonMaxBuf, micMonTargetBuf);
            }

            sfxMonBuf.resize(static_cast<size_t>(frames) * kOutChannels);
            size_t sfxPopped = sfxMonRing_.PopWithDriftTrim(sfxMonBuf.data(), frames, (static_cast<size_t>(engineRate) * 100) / 1000, (static_cast<size_t>(engineRate) * 40) / 1000);
            float sfxMonGain = monitorGain_.load();

            float targetMusicG = (mixMode_.load() == 0) ? 0.0f : musicGain_.load();
            float duckG = deckDuckAutoPaused_.load()
                ? 0.0f
                : (monitorFollowDuck_.load() ? currentDuckGain_.load() : 1.0f);
            // Broadcast PFL Solo-in-Place: while previewing a track in local headphones,
            // smoothly mute the ON-AIR deck music in local headphones (audience continues hearing ON-AIR uninterrupted).
            float pflSoloMute = pflIsPlaying_.load() ? 0.0f : 1.0f;
            float targetGain = monitorGain_.load() * targetMusicG * duckG * pflSoloMute;
            float targetMonMasterMute = masterMuted_.load() ? 0.0f : 1.0f;
            float micG = micGain_.load();
            bool hasAudio = false;
            for (UINT32 i = 0; i < frames; ++i) {
                curGain += (targetGain - curGain) * gainCoeff;
                if (targetMonMasterMute < curMonMasterMute) {
                    curMonMasterMute = std::max(targetMonMasterMute, curMonMasterMute - monMuteStep);
                } else if (targetMonMasterMute > curMonMasterMute) {
                    curMonMasterMute = std::min(targetMonMasterMute, curMonMasterMute + monMuteStep);
                }
                float ml = micMon ? (micMonBuf[static_cast<size_t>(i) * 2] * micG) : 0.0f;
                float mr = micMon ? (micMonBuf[static_cast<size_t>(i) * 2 + 1] * micG) : 0.0f;
                float sl = (i < sfxPopped) ? (sfxMonBuf[static_cast<size_t>(i) * 2] * sfxMonGain) : 0.0f;
                float sr = (i < sfxPopped) ? (sfxMonBuf[static_cast<size_t>(i) * 2 + 1] * sfxMonGain) : 0.0f;
                float l = SoftLimit(monBuf[static_cast<size_t>(i) * 2] * curGain + ml + sl, 0.90f, 0.99f) * curMonMasterMute;
                float r = SoftLimit(monBuf[static_cast<size_t>(i) * 2 + 1] * curGain + mr + sr, 0.90f, 0.99f) * curMonMasterMute;
                monBuf[static_cast<size_t>(i) * 2] = l;
                monBuf[static_cast<size_t>(i) * 2 + 1] = r;
                if (std::fabs(l) > 0.0001f || std::fabs(r) > 0.0001f) hasAudio = true;
            }
            BYTE* dst = nullptr;
            if (SUCCEEDED(rc->GetBuffer(frames, &dst)) && dst) {
                if (hasAudio) {
                    EncodeStereoFloatToFormat(monBuf.data(), frames, monFmt, dst);
                    rc->ReleaseBuffer(frames, 0);
                } else {
                    rc->ReleaseBuffer(frames, AUDCLNT_BUFFERFLAGS_SILENT);
                }
            }
        }
        client->Stop();
        if (mmcss) AvRevertMmThreadCharacteristics(mmcss);
    }

    struct DeckCommand {
        uint64_t gen = 0;
        bool isStop = false;
        int slotIndex = -1;
        std::wstring filePath;
        uint32_t engineRate = 48000;
        int startPositionMs = 0;
        int endPositionMs = 0;
        bool loop = false;
    };

    struct DeckChannel {
        std::mutex cmdMutex;
        std::condition_variable cmdCv;
        DeckCommand pendingCmd;
        bool hasPendingCmd = false;
        std::thread workerThread;
        std::atomic<bool> workerExit{false};
        std::atomic<bool> stopFlag{false};
        std::atomic<uint64_t> gen{0};
        std::atomic<bool> isPlaying{false};
        std::atomic<bool> loop{false};
        std::atomic<int> activeSlot{-1};
        std::atomic<int> startPosMs{0};
        std::atomic<int> endPosMs{0};
        std::atomic<int> pendingSeekMs{-1};
        std::atomic<int> positionMs{0};
        std::atomic<int> durationMs{0};
        std::atomic<float> trackGain{1.0f};
        std::atomic<uint64_t> fadeGen{0};
        std::atomic<int> fadeType{0}; // 0=None, 1=FadeIn, 2=FadeOut
        std::atomic<int> fadeDurationMs{2000};
        FloatRingBuffer mixRing;
        FloatRingBuffer monRing;
    };

    void DeckWorkerThreadProc(int channelIdx) {
        DeckChannel& ch = decks_[channelIdx];
        ScopedCom com(COINIT_MULTITHREADED);
        HRESULT hrMf = MFStartup(MF_VERSION, MFSTARTUP_NOSOCKET);
        if (FAILED(hrMf)) {
            return;
        }

        std::vector<float> decoded;
        std::vector<float> resampled;

        while (!ch.workerExit.load()) {
            DeckCommand cmd;
            {
                std::unique_lock<std::mutex> lk(ch.cmdMutex);
                ch.cmdCv.wait(lk, [&]() {
                    return ch.workerExit.load() || ch.hasPendingCmd;
                });
                if (ch.workerExit.load()) break;
                cmd = std::move(ch.pendingCmd);
                ch.hasPendingCmd = false;
            }

            if (cmd.isStop || ch.gen.load() != cmd.gen || ch.stopFlag.load()) {
                continue;
            }

            const uint64_t myGen = cmd.gen;
            const uint32_t engineRate = cmd.engineRate;

            ComPtr<IMFSourceReader> reader;
            HRESULT hr = MFCreateSourceReaderFromURL(cmd.filePath.c_str(), nullptr, &reader);
            if (ch.gen.load() != myGen || ch.stopFlag.load() || ch.workerExit.load()) continue;
            if (FAILED(hr) || !reader) {
                if (ch.gen.load() == myGen && !ch.stopFlag.load()) {
                    ch.isPlaying.store(false);
                    ch.activeSlot.store(-1);
                }
                continue;
            }

            reader->SetStreamSelection(static_cast<DWORD>(MF_SOURCE_READER_ALL_STREAMS), FALSE);
            hr = reader->SetStreamSelection(static_cast<DWORD>(MF_SOURCE_READER_FIRST_AUDIO_STREAM), TRUE);
            if (ch.gen.load() != myGen || ch.stopFlag.load() || ch.workerExit.load()) continue;
            if (FAILED(hr)) {
                if (ch.gen.load() == myGen && !ch.stopFlag.load()) {
                    ch.isPlaying.store(false);
                    ch.activeSlot.store(-1);
                }
                continue;
            }

            bool usePcm16 = false;
            ComPtr<IMFMediaType> partial;
            hr = MFCreateMediaType(&partial);
            if (SUCCEEDED(hr)) {
                partial->SetGUID(MF_MT_MAJOR_TYPE, MFMediaType_Audio);
                partial->SetGUID(MF_MT_SUBTYPE, MFAudioFormat_Float);
                hr = reader->SetCurrentMediaType(static_cast<DWORD>(MF_SOURCE_READER_FIRST_AUDIO_STREAM), nullptr, partial.Get());
                if (FAILED(hr)) {
                    partial->SetGUID(MF_MT_SUBTYPE, MFAudioFormat_PCM);
                    partial->SetUINT32(MF_MT_AUDIO_BITS_PER_SAMPLE, 16);
                    hr = reader->SetCurrentMediaType(static_cast<DWORD>(MF_SOURCE_READER_FIRST_AUDIO_STREAM), nullptr, partial.Get());
                    if (SUCCEEDED(hr)) usePcm16 = true;
                }
            }
            if (ch.gen.load() != myGen || ch.stopFlag.load() || ch.workerExit.load()) continue;
            if (FAILED(hr)) {
                if (ch.gen.load() == myGen && !ch.stopFlag.load()) {
                    ch.isPlaying.store(false);
                    ch.activeSlot.store(-1);
                }
                continue;
            }

            ComPtr<IMFMediaType> actual;
            hr = reader->GetCurrentMediaType(static_cast<DWORD>(MF_SOURCE_READER_FIRST_AUDIO_STREAM), &actual);
            uint32_t srcRate = 48000;
            uint32_t srcCh = 2;
            uint32_t srcBits = usePcm16 ? 16 : 32;
            if (SUCCEEDED(hr) && actual) {
                actual->GetUINT32(MF_MT_AUDIO_SAMPLES_PER_SECOND, &srcRate);
                actual->GetUINT32(MF_MT_AUDIO_NUM_CHANNELS, &srcCh);
                actual->GetUINT32(MF_MT_AUDIO_BITS_PER_SAMPLE, &srcBits);
            }
            if (srcRate == 0) srcRate = 48000;
            if (srcCh == 0) srcCh = 2;

            int durMs = 0;
            PROPVARIANT var{};
            if (SUCCEEDED(reader->GetPresentationAttribute(static_cast<DWORD>(MF_SOURCE_READER_MEDIASOURCE), MF_PD_DURATION, &var))) {
                if (var.vt == VT_UI8) durMs = static_cast<int>(var.uhVal.QuadPart / 10000ULL);
                else if (var.vt == VT_I8) durMs = static_cast<int>(var.hVal.QuadPart / 10000LL);
                PropVariantClear(&var);
            }
            if (ch.gen.load() != myGen || ch.stopFlag.load() || ch.workerExit.load()) continue;
            ch.durationMs.store(durMs);

            int initSeekMs = std::max(0, cmd.startPositionMs);
            if (durMs > 100 && initSeekMs >= durMs) initSeekMs = 0;
            if (initSeekMs > 0) {
                PROPVARIANT pos{};
                pos.vt = VT_I8;
                pos.hVal.QuadPart = static_cast<LONGLONG>(initSeekMs) * 10000LL;
                if (FAILED(reader->SetCurrentPosition(GUID_NULL, pos))) initSeekMs = 0;
            }
            if (ch.gen.load() != myGen || ch.stopFlag.load() || ch.workerExit.load()) continue;
            ch.positionMs.store(initSeekMs);

            FormatInfo decFmt{};
            decFmt.isFloat = !usePcm16;
            decFmt.bitsPerSample = static_cast<int>(srcBits);
            decFmt.channels = static_cast<int>(srcCh);
            decFmt.blockAlign = static_cast<int>(srcCh * (srcBits / 8));
            decFmt.sampleRate = srcRate;

            const size_t targetBuffered = (static_cast<size_t>(engineRate) * 200) / 1000;
            const size_t chunkFrames = (static_cast<size_t>(engineRate) * 40) / 1000;
            const size_t fadeInFrames = (static_cast<size_t>(engineRate) * 20) / 1000;
            size_t playedFrames = static_cast<size_t>((static_cast<uint64_t>(initSeekMs) * static_cast<uint64_t>(engineRate)) / 1000ULL);
            size_t fadeFramesRemaining = fadeInFrames;

            auto isChPaused = [&]() -> bool {
                return (channelIdx == activeDeckIdx_.load()) && (deckPaused_.load() || deckDuckAutoPaused_.load());
            };

            auto applyPendingSeek = [&]() -> bool {
                int reqMs = ch.pendingSeekMs.exchange(-1);
                if (reqMs < 0) return false;
                if (durMs > 100) reqMs = std::min(durMs - 50, reqMs);
                reqMs = std::max(0, reqMs);
                PROPVARIANT pos{};
                pos.vt = VT_I8;
                pos.hVal.QuadPart = static_cast<LONGLONG>(reqMs) * 10000LL;
                if (SUCCEEDED(reader->SetCurrentPosition(GUID_NULL, pos))) {
                    if (ch.gen.load() == myGen && !ch.stopFlag.load()) {
                        ch.mixRing.Clear();
                        ch.monRing.Clear();
                        playedFrames = static_cast<size_t>((static_cast<uint64_t>(reqMs) * static_cast<uint64_t>(engineRate)) / 1000ULL);
                        ch.positionMs.store(reqMs);
                        fadeFramesRemaining = fadeInFrames;
                    }
                }
                return true;
            };

            while (!ch.stopFlag.load() && !stopAll_.load() && !ch.workerExit.load() && ch.gen.load() == myGen) {
                while (isChPaused() && !ch.stopFlag.load() && !stopAll_.load() && !ch.workerExit.load() && ch.gen.load() == myGen) {
                    applyPendingSeek();
                    std::unique_lock<std::mutex> lk(ch.cmdMutex);
                    ch.cmdCv.wait_for(lk, std::chrono::milliseconds(15), [&]() {
                        return ch.workerExit.load() || ch.stopFlag.load() || ch.gen.load() != myGen ||
                               !isChPaused() || ch.pendingSeekMs.load() >= 0;
                    });
                }
                if (ch.stopFlag.load() || stopAll_.load() || ch.workerExit.load() || ch.gen.load() != myGen) break;

                while (!isChPaused() && !ch.stopFlag.load() && !stopAll_.load() && !ch.workerExit.load() &&
                       ch.gen.load() == myGen && ch.mixRing.BufferedFrames() > targetBuffered) {
                    if (ch.pendingSeekMs.load() >= 0) break;
                    std::unique_lock<std::mutex> lk(ch.cmdMutex);
                    ch.cmdCv.wait_for(lk, std::chrono::milliseconds(5), [&]() {
                        return ch.workerExit.load() || ch.stopFlag.load() || ch.gen.load() != myGen ||
                               isChPaused() || ch.pendingSeekMs.load() >= 0;
                    });
                }
                if (ch.stopFlag.load() || stopAll_.load() || ch.workerExit.load() || ch.gen.load() != myGen) break;
                if (isChPaused()) continue;

                applyPendingSeek();

                DWORD streamIdx = 0, flags = 0;
                LONGLONG timestamp = 0;
                ComPtr<IMFSample> sample;
                hr = reader->ReadSample(static_cast<DWORD>(MF_SOURCE_READER_FIRST_AUDIO_STREAM), 0, &streamIdx, &flags, &timestamp, &sample);
                if (FAILED(hr)) break;
                if (ch.stopFlag.load() || stopAll_.load() || ch.workerExit.load() || ch.gen.load() != myGen) break;
                if (ch.pendingSeekMs.load() >= 0) continue;

                if (flags & MF_SOURCE_READERF_CURRENTMEDIATYPECHANGED) {
                    ComPtr<IMFMediaType> newActual;
                    if (SUCCEEDED(reader->GetCurrentMediaType(static_cast<DWORD>(MF_SOURCE_READER_FIRST_AUDIO_STREAM), &newActual)) && newActual) {
                        uint32_t newRate = srcRate, newCh = srcCh, newBits = srcBits;
                        newActual->GetUINT32(MF_MT_AUDIO_SAMPLES_PER_SECOND, &newRate);
                        newActual->GetUINT32(MF_MT_AUDIO_NUM_CHANNELS, &newCh);
                        newActual->GetUINT32(MF_MT_AUDIO_BITS_PER_SAMPLE, &newBits);
                        if (newRate > 0) srcRate = newRate;
                        if (newCh > 0) srcCh = newCh;
                        if (newBits > 0) srcBits = newBits;
                        decFmt.channels = static_cast<int>(srcCh);
                        decFmt.bitsPerSample = static_cast<int>(srcBits);
                        decFmt.blockAlign = static_cast<int>(srcCh * (srcBits / 8));
                        decFmt.sampleRate = srcRate;
                    }
                }

                if (flags & MF_SOURCE_READERF_ENDOFSTREAM) {
                    if (channelIdx == activeDeckIdx_.load() && ch.loop.load() && !ch.stopFlag.load() && !stopAll_.load() && !ch.workerExit.load() && ch.gen.load() == myGen) {
                        int loopStart = ch.startPosMs.load();
                        if (durMs > 100 && loopStart >= durMs) loopStart = 0;
                        PROPVARIANT pos{};
                        pos.vt = VT_I8;
                        pos.hVal.QuadPart = static_cast<LONGLONG>(loopStart) * 10000LL;
                        reader->SetCurrentPosition(GUID_NULL, pos);
                        playedFrames = static_cast<size_t>((static_cast<uint64_t>(loopStart) * static_cast<uint64_t>(engineRate)) / 1000ULL);
                        ch.positionMs.store(loopStart);
                        fadeFramesRemaining = fadeInFrames;
                        continue;
                    }
                    break;
                }

                if (!sample) continue;
                ComPtr<IMFMediaBuffer> buf;
                if (FAILED(sample->ConvertToContiguousBuffer(&buf)) || !buf) continue;
                BYTE* data = nullptr;
                DWORD maxLen = 0, curLen = 0;
                if (FAILED(buf->Lock(&data, &maxLen, &curLen)) || !data || curLen == 0) continue;

                uint32_t frames = curLen / static_cast<uint32_t>(std::max(1, decFmt.blockAlign));
                if (frames > 0) DecodeToStereoFloat(data, frames, decFmt, false, decoded);
                else decoded.clear();
                buf->Unlock();
                if (decoded.empty()) continue;

                const std::vector<float>* toPush = &decoded;
                if (srcRate != engineRate) {
                    LinearResampleStereo(decoded, srcRate, engineRate, resampled);
                    toPush = &resampled;
                }

                if (ch.pendingSeekMs.load() >= 0) continue;
                if (ch.stopFlag.load() || stopAll_.load() || ch.workerExit.load() || ch.gen.load() != myGen) break;

                size_t outFrames = toPush->size() / kOutChannels;
                if (fadeFramesRemaining > 0) {
                    std::vector<float>& mut = const_cast<std::vector<float>&>(*toPush);
                    size_t done = fadeInFrames - fadeFramesRemaining;
                    size_t n = std::min(outFrames, fadeFramesRemaining);
                    for (size_t i = 0; i < n; ++i) {
                        float g = static_cast<float>(done + i) / static_cast<float>(fadeInFrames);
                        g = g * g;
                        mut[i * 2] *= g;
                        mut[i * 2 + 1] *= g;
                    }
                    fadeFramesRemaining -= n;
                }

                if (ch.gen.load() != myGen || ch.stopFlag.load() || ch.workerExit.load()) break;

                int trimEnd = ch.endPosMs.load();
                int effEndMs = (trimEnd > 0 && (durMs <= 0 || trimEnd < durMs)) ? trimEnd : durMs;
                bool hitTrimEnd = false;
                size_t keepFrames = outFrames;
                if (trimEnd > 0 && effEndMs > 0) {
                    size_t endFrame = static_cast<size_t>((static_cast<uint64_t>(effEndMs) * static_cast<uint64_t>(engineRate)) / 1000ULL);
                    if (playedFrames >= endFrame) {
                        keepFrames = 0;
                        hitTrimEnd = true;
                    } else if (playedFrames + outFrames >= endFrame) {
                        keepFrames = endFrame - playedFrames;
                        hitTrimEnd = true;
                    }
                }

                bool seekInterrupted = false;
                if (keepFrames > 0) {
                    if (hitTrimEnd) {
                        std::vector<float>& mut = const_cast<std::vector<float>&>(*toPush);
                        size_t tailFade = std::min(keepFrames, (static_cast<size_t>(engineRate) * 10) / 1000);
                        if (tailFade > 0) {
                            size_t fadeStart = keepFrames - tailFade;
                            for (size_t i = 0; i < tailFade; ++i) {
                                float g = 1.0f - (static_cast<float>(i + 1) / static_cast<float>(tailFade));
                                mut[(fadeStart + i) * 2] *= g;
                                mut[(fadeStart + i) * 2 + 1] *= g;
                            }
                        }
                    }

                    // Push in fine 40ms chunks with backpressure so large MF MP3 packets (e.g. 504ms @ 128kbps)
                    // NEVER overflow mixRing/monRing or trigger drift-trim frame drops.
                    size_t offset = 0;
                    while (offset < keepFrames && !ch.stopFlag.load() && !stopAll_.load() && !ch.workerExit.load() && ch.gen.load() == myGen) {
                        while (isChPaused() && !ch.stopFlag.load() && !stopAll_.load() && !ch.workerExit.load() && ch.gen.load() == myGen) {
                            if (applyPendingSeek()) {
                                seekInterrupted = true;
                                break;
                            }
                            std::unique_lock<std::mutex> lk(ch.cmdMutex);
                            ch.cmdCv.wait_for(lk, std::chrono::milliseconds(15), [&]() {
                                return ch.workerExit.load() || ch.stopFlag.load() || ch.gen.load() != myGen ||
                                       !isChPaused() || ch.pendingSeekMs.load() >= 0;
                            });
                        }
                        if (seekInterrupted || ch.stopFlag.load() || stopAll_.load() || ch.workerExit.load() || ch.gen.load() != myGen) break;
                        if (ch.pendingSeekMs.load() >= 0) {
                            seekInterrupted = true;
                            break;
                        }

                        while (!isChPaused() && !ch.stopFlag.load() && !stopAll_.load() && !ch.workerExit.load() &&
                               ch.gen.load() == myGen && ch.mixRing.BufferedFrames() > targetBuffered) {
                            if (ch.pendingSeekMs.load() >= 0) {
                                seekInterrupted = true;
                                break;
                            }
                            std::unique_lock<std::mutex> lk(ch.cmdMutex);
                            ch.cmdCv.wait_for(lk, std::chrono::milliseconds(5), [&]() {
                                return ch.workerExit.load() || ch.stopFlag.load() || ch.gen.load() != myGen ||
                                       isChPaused() || ch.pendingSeekMs.load() >= 0;
                            });
                        }
                        if (seekInterrupted || ch.stopFlag.load() || stopAll_.load() || ch.workerExit.load() || ch.gen.load() != myGen) break;
                        if (isChPaused()) continue;
                        if (ch.pendingSeekMs.load() >= 0) {
                            seekInterrupted = true;
                            break;
                        }

                        size_t step = std::min(keepFrames - offset, chunkFrames);
                        ch.mixRing.Push(toPush->data() + offset * kOutChannels, step);
                        ch.monRing.Push(toPush->data() + offset * kOutChannels, step);
                        offset += step;
                        playedFrames += step;

                        int posMs = static_cast<int>((static_cast<uint64_t>(playedFrames) * 1000ULL) / static_cast<uint64_t>(engineRate));
                        if (effEndMs > 0 && posMs > effEndMs) posMs = effEndMs;
                        else if (durMs > 0 && posMs > durMs) posMs = durMs;
                        ch.positionMs.store(posMs);
                    }
                }
                if (seekInterrupted || ch.pendingSeekMs.load() >= 0) continue;
                if (ch.stopFlag.load() || stopAll_.load() || ch.workerExit.load() || ch.gen.load() != myGen) break;

                if (keepFrames == 0) {
                    int posMs = static_cast<int>((static_cast<uint64_t>(playedFrames) * 1000ULL) / static_cast<uint64_t>(engineRate));
                    if (effEndMs > 0 && posMs > effEndMs) posMs = effEndMs;
                    else if (durMs > 0 && posMs > durMs) posMs = durMs;
                    ch.positionMs.store(posMs);
                }

                if (hitTrimEnd) {
                    if (channelIdx == activeDeckIdx_.load() && ch.loop.load() && !ch.stopFlag.load() && !stopAll_.load() && !ch.workerExit.load() && ch.gen.load() == myGen) {
                        int loopStart = ch.startPosMs.load();
                        if (effEndMs > 200 && loopStart >= effEndMs - 200) loopStart = 0;
                        PROPVARIANT pos{};
                        pos.vt = VT_I8;
                        pos.hVal.QuadPart = static_cast<LONGLONG>(loopStart) * 10000LL;
                        reader->SetCurrentPosition(GUID_NULL, pos);
                        playedFrames = static_cast<size_t>((static_cast<uint64_t>(loopStart) * static_cast<uint64_t>(engineRate)) / 1000ULL);
                        ch.positionMs.store(loopStart);
                        fadeFramesRemaining = fadeInFrames;
                        continue;
                    }
                    break;
                }
            }

            if (!ch.stopFlag.load() && !stopAll_.load() && !ch.workerExit.load() && ch.gen.load() == myGen) {
                for (int w = 0; w < 65 && !ch.stopFlag.load() && !stopAll_.load() && !ch.workerExit.load() && ch.gen.load() == myGen; ++w) {
                    if (ch.mixRing.BufferedFrames() == 0) break;
                    std::unique_lock<std::mutex> lk(ch.cmdMutex);
                    ch.cmdCv.wait_for(lk, std::chrono::milliseconds(10), [&]() {
                        return ch.workerExit.load() || ch.stopFlag.load() || ch.gen.load() != myGen;
                    });
                }
                std::lock_guard<std::mutex> lk(ch.cmdMutex);
                if (!ch.hasPendingCmd && ch.gen.load() == myGen && !ch.stopFlag.load() && !ch.workerExit.load()) {
                    ch.isPlaying.store(false);
                    ch.activeSlot.store(-1);
                    ch.positionMs.store(0);
                    if (channelIdx == activeDeckIdx_.load()) {
                        deckFadingOut_.store(false);
                        deckLevel_.store(0.0f);
                    }
                }
            }
        }

        MFShutdown();
    }

    void RecWorkerThreadProc(std::wstring filePath, uint32_t engineRate, int bitrateBps) {
        ScopedCom com(COINIT_MULTITHREADED);
        HRESULT hrMf = MFStartup(MF_VERSION, MFSTARTUP_NOSOCKET);
        if (FAILED(hrMf)) {
            recStartHr_.store(hrMf);
            if (recReadyEvent_.Get()) SetEvent(recReadyEvent_.Get());
            return;
        }

        const uint32_t encRate = (engineRate == 44100 || engineRate == 48000) ? engineRate : 48000;
        ComPtr<IMFAttributes> attrs;
        HRESULT hr = MFCreateAttributes(&attrs, 2);
        if (SUCCEEDED(hr) && attrs) {
            attrs->SetGUID(MF_TRANSCODE_CONTAINERTYPE, MFTranscodeContainerType_MPEG4);
            attrs->SetUINT32(MF_SINK_WRITER_DISABLE_THROTTLING, TRUE);
        }

        ComPtr<IMFSinkWriter> writer;
        DWORD streamIdx = 0;

        auto tryConfigureAac = [&](uint32_t avgBytesPerSec) -> HRESULT {
            ComPtr<IMFSinkWriter> candidate;
            HRESULT r = MFCreateSinkWriterFromURL(filePath.c_str(), nullptr, attrs.Get(), &candidate);
            if (FAILED(r) || !candidate) return FAILED(r) ? r : E_POINTER;
            ComPtr<IMFMediaType> outType;
            r = MFCreateMediaType(&outType);
            if (FAILED(r)) return r;
            outType->SetGUID(MF_MT_MAJOR_TYPE, MFMediaType_Audio);
            outType->SetGUID(MF_MT_SUBTYPE, MFAudioFormat_AAC);
            outType->SetUINT32(MF_MT_AUDIO_BITS_PER_SAMPLE, 16);
            outType->SetUINT32(MF_MT_AUDIO_SAMPLES_PER_SECOND, encRate);
            outType->SetUINT32(MF_MT_AUDIO_NUM_CHANNELS, kOutChannels);
            outType->SetUINT32(MF_MT_AUDIO_AVG_BYTES_PER_SECOND, avgBytesPerSec);
            outType->SetUINT32(MF_MT_AAC_PAYLOAD_TYPE, 0);
            outType->SetUINT32(MF_MT_AAC_AUDIO_PROFILE_LEVEL_INDICATION, 0x29);
            DWORD candStreamIdx = 0;
            r = candidate->AddStream(outType.Get(), &candStreamIdx);
            if (FAILED(r)) return r;

            ComPtr<IMFMediaType> inType;
            r = MFCreateMediaType(&inType);
            if (FAILED(r)) return r;
            inType->SetGUID(MF_MT_MAJOR_TYPE, MFMediaType_Audio);
            inType->SetGUID(MF_MT_SUBTYPE, MFAudioFormat_PCM);
            inType->SetUINT32(MF_MT_AUDIO_BITS_PER_SAMPLE, 16);
            inType->SetUINT32(MF_MT_AUDIO_SAMPLES_PER_SECOND, encRate);
            inType->SetUINT32(MF_MT_AUDIO_NUM_CHANNELS, kOutChannels);
            inType->SetUINT32(MF_MT_AUDIO_BLOCK_ALIGNMENT, kOutChannels * sizeof(int16_t));
            inType->SetUINT32(MF_MT_AUDIO_AVG_BYTES_PER_SECOND, encRate * kOutChannels * sizeof(int16_t));
            r = candidate->SetInputMediaType(candStreamIdx, inType.Get(), nullptr);
            if (SUCCEEDED(r)) {
                writer = candidate;
                streamIdx = candStreamIdx;
            }
            return r;
        };

        if (SUCCEEDED(hr)) {
            uint32_t wantBytes = static_cast<uint32_t>(std::max(8000, std::min(24000, bitrateBps / 8)));
            hr = tryConfigureAac(wantBytes);
            if (FAILED(hr) && wantBytes != 12000) hr = tryConfigureAac(12000);
            if (FAILED(hr) && wantBytes != 16000) hr = tryConfigureAac(16000);
        }
        if (SUCCEEDED(hr)) {
            hr = writer->BeginWriting();
        }
        recStartHr_.store(hr);
        if (FAILED(hr)) {
            if (recReadyEvent_.Get()) SetEvent(recReadyEvent_.Get());
            MFShutdown();
            return;
        }
        recActive_.store(true);
        if (recReadyEvent_.Get()) SetEvent(recReadyEvent_.Get());

        const size_t chunkFrames = 2048;
        std::vector<float> fBuf(chunkFrames * kOutChannels);
        std::vector<float> resBuf;
        std::vector<int16_t> pcmBuf;
        uint64_t totalEncFrames = 0;

        auto writeFrames = [&](const float* src, size_t nFrames) {
            if (!src || nFrames == 0) return;
            pcmBuf.resize(nFrames * kOutChannels);
            for (size_t i = 0; i < nFrames * kOutChannels; ++i) {
                float s = src[i];
                if (!std::isfinite(s)) s = 0.0f;
                s = std::max(-1.0f, std::min(1.0f, s));
                pcmBuf[i] = static_cast<int16_t>(s * 32767.0f);
            }
            DWORD byteLen = static_cast<DWORD>(pcmBuf.size() * sizeof(int16_t));
            ComPtr<IMFMediaBuffer> mb;
            if (FAILED(MFCreateMemoryBuffer(byteLen, &mb)) || !mb) return;
            BYTE* pDst = nullptr;
            if (SUCCEEDED(mb->Lock(&pDst, nullptr, nullptr)) && pDst) {
                std::memcpy(pDst, pcmBuf.data(), byteLen);
                mb->Unlock();
                mb->SetCurrentLength(byteLen);
            }
            ComPtr<IMFSample> sample;
            if (FAILED(MFCreateSample(&sample)) || !sample) return;
            sample->AddBuffer(mb.Get());
            LONGLONG sampleTime = static_cast<LONGLONG>((totalEncFrames * 10000000ULL) / encRate);
            LONGLONG sampleDur = static_cast<LONGLONG>((static_cast<uint64_t>(nFrames) * 10000000ULL) / encRate);
            sample->SetSampleTime(sampleTime);
            sample->SetSampleDuration(sampleDur);
            if (SUCCEEDED(writer->WriteSample(streamIdx, sample.Get()))) {
                totalEncFrames += nFrames;
                recFramesWritten_.store(totalEncFrames);
            }
        };

        auto pumpRing = [&](bool drainAll) {
            while (true) {
                size_t avail = recRing_.BufferedFrames();
                if (avail == 0) break;
                if (!drainAll && avail < 1024) break;
                size_t take = std::min(avail, chunkFrames);
                fBuf.resize(take * kOutChannels);
                size_t got = recRing_.Pop(fBuf.data(), take);
                if (got == 0) break;
                if (engineRate != encRate) {
                    fBuf.resize(got * kOutChannels);
                    LinearResampleStereo(fBuf, engineRate, encRate, resBuf);
                    writeFrames(resBuf.data(), resBuf.size() / kOutChannels);
                } else {
                    writeFrames(fBuf.data(), got);
                }
            }
        };

        while (!recStopRequested_.load()) {
            WaitForSingleObject(recEvent_.Get(), 40);
            pumpRing(false);
        }
        pumpRing(true);
        writer->Finalize();
        writer.Reset();
        recActive_.store(false);
        MFShutdown();
    }

    std::mutex ctrlMutex_;
    std::mutex deckMutex_;
    DeckChannel decks_[2];
    std::atomic<int> activeDeckIdx_{0};
    std::atomic<bool> deckFadingOut_{false};
    size_t deckRingCapacityFrames_ = 0;

    std::mutex recMutex_;
    std::thread recThread_;
    HandleHolder recReadyEvent_;
    HandleHolder recEvent_;
    std::wstring recFilePath_;
    int recBitrateBps_ = 96000;
    std::atomic<HRESULT> recStartHr_{E_FAIL};
    std::atomic<bool> recActive_{false};
    std::atomic<bool> recStopRequested_{false};
    std::atomic<uint64_t> recFramesWritten_{0};
    std::atomic<uint32_t> recSampleRate_{48000};
    FloatRingBuffer recRing_;

    std::mutex monitorMutex_;
    std::thread renderThread_;
    std::thread monitorThread_;
    std::thread micThread_;
    std::thread musicThread_;

    HandleHolder renderReadyEvent_;
    HandleHolder micReadyEvent_;
    HandleHolder musicReadyEvent_;

    std::atomic<HRESULT> renderStartHr_{E_FAIL};
    std::atomic<HRESULT> micStartHr_{E_FAIL};
    std::atomic<HRESULT> lastMusicErrorHr_{S_OK};

    std::atomic<bool> stopAll_{false};
    std::atomic<bool> stopMusic_{false};
    std::atomic<bool> stopMonitor_{false};
    std::atomic<bool> isRunning_{false};
    std::atomic<uint32_t> sampleRate_{48000};
    std::atomic<int> processLoopbackSupported_{-1};

    std::atomic<int> mixMode_{1}; // 0=MicOnly, 1=MicAndMusic, 2=MusicOnly
    std::atomic<float> micGain_{1.0f};
    std::atomic<bool> micMuted_{false};
    std::atomic<float> masterGain_{1.0f};
    std::atomic<bool> masterMuted_{false};
    std::atomic<float> musicGain_{1.0f};
    std::atomic<float> monitorGain_{0.8f};
    std::atomic<bool> monitorMicEnabled_{false};
    std::atomic<bool> monitorFollowDuck_{true};
    std::atomic<bool> duckingEnabled_{true};
    std::atomic<float> duckingAmount_{0.65f};
    std::atomic<float> duckingThreshold_{0.018f};
    std::atomic<int> duckHoldMs_{1500};
    std::atomic<int> duckReleaseMs_{2500};
    std::atomic<float> externalCompGain_{1.0f};
    std::atomic<int> loopbackToAir_{1};
    std::atomic<bool> musicCapIsFloat_{true};
    std::atomic<float> currentDuckGain_{1.0f};
    std::atomic<bool> isDuckingActive_{false};
    std::atomic<bool> noiseGateEnabled_{true};
    std::atomic<float> noiseGateStrength_{0.55f};
    std::atomic<bool> limiterEnabled_{true};
    std::atomic<float> limiterThreshDb_{-3.0f};
    std::atomic<bool> musicBoostEnabled_{true};
    std::atomic<bool> eqEnabled_{false};
    std::atomic<int> micFxPreset_{0};
    std::atomic<float> micFxIntensity_{0.55f};
    std::atomic<float> eqBandsDb_[kEqBandCount]{};
    std::atomic<float> eqPreampDb_{0.0f};
    std::atomic<float> eqStereoWidth_{1.0f};
    std::atomic<uint32_t> eqVersion_{0};

    std::atomic<bool> deckPaused_{false};
    std::atomic<bool> deckDuckAutoPaused_{false};
    std::atomic<bool> deckLoop_{false};
    std::atomic<float> deckLevel_{0.0f};

    std::mutex pflMutex_;
    std::mutex pflCmdMutex_;
    std::condition_variable pflCmdCv_;
    std::thread pflThread_;
    std::atomic<bool> pflWorkerExit_{false};
    std::atomic<uint64_t> pflGen_{0};
    std::atomic<bool> stopPfl_{false};
    std::atomic<bool> pflIsPlaying_{false};
    std::atomic<int> pflActiveSlot_{-1};
    std::atomic<int> pflPendingSeekMs_{-1};
    std::atomic<int> pflPositionMs_{0};
    std::atomic<float> pflGain_{0.75f};
    PflCommand pendingPflCmd_;
    bool hasPendingPflCmd_ = false;

    std::atomic<float> micLevel_{0.0f};
    std::atomic<float> musicLevel_{0.0f};
    std::atomic<float> outputLevel_{0.0f};
    std::atomic<uint32_t> micPackets_{0};
    std::atomic<uint32_t> musicPackets_{0};
    std::atomic<uint32_t> renderCallbacks_{0};

    std::wstring micDeviceId_;
    std::wstring outputDeviceId_;
    std::wstring loopbackDeviceId_;
    std::wstring monitorDeviceId_;
    int musicSourceMode_ = 3;
    uint32_t targetPid_ = 0;

    FloatRingBuffer micRing_;
    FloatRingBuffer musicRing_;
    FloatRingBuffer micMonRing_;
    FloatRingBuffer sfxMonRing_;
    SfxOverlayEngine sfxEngine_;
};

} // namespace

// Undocumented Windows PolicyConfig COM interfaces for setting system default audio endpoints
static const GUID CLSID_CPolicyConfigClient = { 0x870af99c, 0x171d, 0x4f9e, { 0xaf, 0x0d, 0xe6, 0x3d, 0xf4, 0x0c, 0x2b, 0xc9 } };

MIDL_INTERFACE("f8679f50-850a-41cf-9c72-430f290290c8")
IPolicyConfig : public IUnknown {
public:
    virtual HRESULT STDMETHODCALLTYPE GetMixFormat(PCWSTR, WAVEFORMATEX**) = 0;
    virtual HRESULT STDMETHODCALLTYPE GetDeviceFormat(PCWSTR, INT, WAVEFORMATEX**) = 0;
    virtual HRESULT STDMETHODCALLTYPE ResetDeviceFormat(PCWSTR) = 0;
    virtual HRESULT STDMETHODCALLTYPE SetDeviceFormat(PCWSTR, WAVEFORMATEX*, WAVEFORMATEX*) = 0;
    virtual HRESULT STDMETHODCALLTYPE GetProcessingPeriod(PCWSTR, INT, PINT64, PINT64) = 0;
    virtual HRESULT STDMETHODCALLTYPE SetProcessingPeriod(PCWSTR, PINT64) = 0;
    virtual HRESULT STDMETHODCALLTYPE GetShareMode(PCWSTR, void*) = 0;
    virtual HRESULT STDMETHODCALLTYPE SetShareMode(PCWSTR, void*) = 0;
    virtual HRESULT STDMETHODCALLTYPE GetPropertyValue(PCWSTR, BOOL, const PROPERTYKEY&, PROPVARIANT*) = 0;
    virtual HRESULT STDMETHODCALLTYPE SetPropertyValue(PCWSTR, BOOL, const PROPERTYKEY&, PROPVARIANT*) = 0;
    virtual HRESULT STDMETHODCALLTYPE SetDefaultEndpoint(PCWSTR wszDeviceId, ERole eRole) = 0;
    virtual HRESULT STDMETHODCALLTYPE SetEndpointVisibility(PCWSTR, INT) = 0;
};

MIDL_INTERFACE("568b9108-44bf-40b4-9006-86afe5b5a620")
IPolicyConfigVista : public IUnknown {
public:
    virtual HRESULT STDMETHODCALLTYPE GetMixFormat(PCWSTR, WAVEFORMATEX**) = 0;
    virtual HRESULT STDMETHODCALLTYPE GetDeviceFormat(PCWSTR, INT, WAVEFORMATEX**) = 0;
    virtual HRESULT STDMETHODCALLTYPE SetDeviceFormat(PCWSTR, WAVEFORMATEX*, WAVEFORMATEX*) = 0;
    virtual HRESULT STDMETHODCALLTYPE GetProcessingPeriod(PCWSTR, INT, PINT64, PINT64) = 0;
    virtual HRESULT STDMETHODCALLTYPE SetProcessingPeriod(PCWSTR, PINT64) = 0;
    virtual HRESULT STDMETHODCALLTYPE GetShareMode(PCWSTR, void*) = 0;
    virtual HRESULT STDMETHODCALLTYPE SetShareMode(PCWSTR, void*) = 0;
    virtual HRESULT STDMETHODCALLTYPE GetPropertyValue(PCWSTR, BOOL, const PROPERTYKEY&, PROPVARIANT*) = 0;
    virtual HRESULT STDMETHODCALLTYPE SetPropertyValue(PCWSTR, BOOL, const PROPERTYKEY&, PROPVARIANT*) = 0;
    virtual HRESULT STDMETHODCALLTYPE SetDefaultEndpoint(PCWSTR wszDeviceId, ERole eRole) = 0;
    virtual HRESULT STDMETHODCALLTYPE SetEndpointVisibility(PCWSTR, INT) = 0;
};

struct ProcSnapEntry {
    uint32_t parentPid = 0;
    std::wstring exeName;
};

static std::map<uint32_t, ProcSnapEntry> BuildProcessSnapshotMap() {
    std::map<uint32_t, ProcSnapEntry> map;
    HANDLE snap = CreateToolhelp32Snapshot(TH32CS_SNAPPROCESS, 0);
    if (snap == INVALID_HANDLE_VALUE) return map;
    PROCESSENTRY32W pe{};
    pe.dwSize = sizeof(pe);
    if (Process32FirstW(snap, &pe)) {
        do {
            ProcSnapEntry e;
            e.parentPid = pe.th32ParentProcessID;
            e.exeName = pe.szExeFile;
            map[pe.th32ProcessID] = std::move(e);
        } while (Process32NextW(snap, &pe));
    }
    CloseHandle(snap);
    return map;
}

static uint32_t FindSameExeRootPid(uint32_t pid, const std::map<uint32_t, ProcSnapEntry>& snapMap) {
    auto it = snapMap.find(pid);
    if (it == snapMap.end()) return pid;
    const std::wstring targetExe = it->second.exeName;
    uint32_t cur = pid;
    for (int depth = 0; depth < 16; ++depth) {
        auto curIt = snapMap.find(cur);
        if (curIt == snapMap.end()) break;
        uint32_t parent = curIt->second.parentPid;
        if (parent == 0 || parent == cur) break;
        auto pIt = snapMap.find(parent);
        if (pIt == snapMap.end()) break;
        if (_wcsicmp(pIt->second.exeName.c_str(), targetExe.c_str()) != 0) break;
        cur = parent;
    }
    return cur;
}

static int GetAppPriorityScore(const std::wstring& exeName) {
    static const wchar_t* kKnownApps[] = {
        L"cloudmusic.exe", L"qqmusic.exe", L"kugou.exe", L"kwmusic.exe",
        L"spotify.exe", L"yesplaymusic.exe", L"lx-music-desktop.exe", L"applemusic.exe",
        L"foobar2000.exe", L"potplayermini64.exe", L"potplayermini.exe", L"vlc.exe",
        L"bilibili.exe", L"douyin.exe", L"chrome.exe", L"msedge.exe", L"firefox.exe",
        L"wechat.exe", L"weixin.exe", L"qq.exe", L"discord.exe", L"yy.exe", L"kook.exe",
        L"telegram.exe"
    };
    for (size_t i = 0; i < _countof(kKnownApps); ++i) {
        if (_wcsicmp(exeName.c_str(), kKnownApps[i]) == 0) {
            return (i < 14) ? 2 : 1;
        }
    }
    return 0;
}

extern "C" {

MMM_API int __cdecl MMM_ProbeProcessLoopback(int* outHResult) {
    return AudioEngine::Instance().ProbeProcessLoopback(outHResult);
}

MMM_API int __cdecl MMM_EnumDevices(int dataFlow, MMM_DeviceInfo* buffer, int maxCount) {
    ScopedCom com(COINIT_MULTITHREADED);
    ComPtr<IMMDeviceEnumerator> enumerator;
    if (FAILED(CoCreateInstance(__uuidof(MMDeviceEnumerator), nullptr, CLSCTX_ALL, IID_PPV_ARGS(&enumerator)))) {
        return 0;
    }

    EDataFlow flow = (dataFlow == 1) ? eCapture : eRender;
    std::wstring defaultId;
    {
        ComPtr<IMMDevice> defDev;
        if (SUCCEEDED(enumerator->GetDefaultAudioEndpoint(flow, eConsole, &defDev)) && defDev) {
            defaultId = GetDeviceIdString(defDev.Get());
        }
    }

    ComPtr<IMMDeviceCollection> coll;
    if (FAILED(enumerator->EnumAudioEndpoints(flow, DEVICE_STATE_ACTIVE, &coll)) || !coll) {
        return 0;
    }

    UINT count = 0;
    coll->GetCount(&count);
    if (!buffer || maxCount <= 0) return static_cast<int>(count);

    int written = 0;
    for (UINT i = 0; i < count && written < maxCount; ++i) {
        ComPtr<IMMDevice> dev;
        if (FAILED(coll->Item(i, &dev)) || !dev) continue;
        std::wstring id = GetDeviceIdString(dev.Get());
        std::wstring name = GetDeviceFriendlyName(dev.Get());
        MMM_DeviceInfo info{};
        CopyWide(info.id, _countof(info.id), id);
        CopyWide(info.name, _countof(info.name), name);
        info.isDefault = (!defaultId.empty() && id == defaultId) ? 1 : 0;
        info.isVirtualCable = IsVirtualCableName(name) ? 1 : 0;
        buffer[written++] = info;
    }
    return written;
}

MMM_API int __cdecl MMM_EnumAudioProcesses(MMM_ProcessInfo* buffer, int maxCount) {
    ScopedCom com(COINIT_MULTITHREADED);
    const uint32_t selfPid = GetCurrentProcessId();

    const auto snapMap = BuildProcessSnapshotMap();

    struct TreeAgg {
        int hasSession = 0;
        int isPlaying = 0;
        std::wstring rootTitle;
        std::wstring childTitle;
        std::wstring exeName;
    };
    std::map<uint32_t, TreeAgg> trees;

    auto ensureTree = [&](uint32_t rawPid) -> uint32_t {
        uint32_t rootPid = FindSameExeRootPid(rawPid, snapMap);
        auto& agg = trees[rootPid];
        if (agg.exeName.empty()) {
            auto sIt = snapMap.find(rootPid);
            if (sIt != snapMap.end() && !sIt->second.exeName.empty()) {
                agg.exeName = sIt->second.exeName;
            } else {
                agg.exeName = GetProcessExeName(rootPid);
            }
        }
        return rootPid;
    };

    ComPtr<IMMDeviceEnumerator> enumerator;
    if (SUCCEEDED(CoCreateInstance(__uuidof(MMDeviceEnumerator), nullptr, CLSCTX_ALL, IID_PPV_ARGS(&enumerator)))) {
        ComPtr<IMMDeviceCollection> coll;
        if (SUCCEEDED(enumerator->EnumAudioEndpoints(eRender, DEVICE_STATE_ACTIVE, &coll)) && coll) {
            UINT devCount = 0;
            coll->GetCount(&devCount);
            for (UINT i = 0; i < devCount; ++i) {
                ComPtr<IMMDevice> dev;
                if (FAILED(coll->Item(i, &dev)) || !dev) continue;
                ComPtr<IAudioSessionManager2> mgr;
                if (FAILED(dev->Activate(__uuidof(IAudioSessionManager2), CLSCTX_ALL, nullptr, reinterpret_cast<void**>(mgr.GetAddressOf())))) continue;
                ComPtr<IAudioSessionEnumerator> sessions;
                if (FAILED(mgr->GetSessionEnumerator(&sessions)) || !sessions) continue;
                int sCount = 0;
                sessions->GetCount(&sCount);
                for (int s = 0; s < sCount; ++s) {
                    ComPtr<IAudioSessionControl> ctl;
                    if (FAILED(sessions->GetSession(s, &ctl)) || !ctl) continue;
                    ComPtr<IAudioSessionControl2> ctl2;
                    if (FAILED(ctl.As(&ctl2))) continue;
                    DWORD pid = 0;
                    if (FAILED(ctl2->GetProcessId(&pid)) || pid == 0 || pid == selfPid) continue;
                    AudioSessionState state = AudioSessionStateInactive;
                    ctl->GetState(&state);
                    uint32_t rootPid = ensureTree(pid);
                    auto& agg = trees[rootPid];
                    agg.hasSession = 1;
                    if (state == AudioSessionStateActive) agg.isPlaying = 1;
                }
            }
        }
    }

    std::map<uint32_t, std::wstring> windowTitles;
    EnumWindowsContext ctx{&windowTitles, selfPid};
    EnumWindows(EnumWindowsProc, reinterpret_cast<LPARAM>(&ctx));

    for (const auto& kv : windowTitles) {
        uint32_t rawPid = kv.first;
        const std::wstring& title = kv.second;
        uint32_t rootPid = ensureTree(rawPid);
        auto& agg = trees[rootPid];
        if (rawPid == rootPid) {
            if (agg.rootTitle.empty()) agg.rootTitle = title;
        } else {
            if (agg.childTitle.empty()) agg.childTitle = title;
        }
    }

    std::vector<MMM_ProcessInfo> list;
    list.reserve(trees.size());

    for (const auto& kv : trees) {
        uint32_t rootPid = kv.first;
        const TreeAgg& agg = kv.second;
        if (rootPid == selfPid) continue;
        if (agg.exeName.empty()) continue;
        if (_wcsicmp(agg.exeName.c_str(), L"explorer.exe") == 0 && !agg.isPlaying) continue;

        std::wstring title = !agg.rootTitle.empty() ? agg.rootTitle : (!agg.childTitle.empty() ? agg.childTitle : agg.exeName);
        if (!agg.hasSession && !agg.isPlaying && agg.rootTitle.empty() && agg.childTitle.empty()) continue;

        MMM_ProcessInfo info{};
        info.pid = rootPid;
        info.isPlayingAudio = agg.isPlaying;
        CopyWide(info.processName, _countof(info.processName), agg.exeName);
        CopyWide(info.displayTitle, _countof(info.displayTitle), title);
        list.push_back(info);
    }

    std::sort(list.begin(), list.end(), [](const MMM_ProcessInfo& a, const MMM_ProcessInfo& b) {
        if (a.isPlayingAudio != b.isPlayingAudio) return a.isPlayingAudio > b.isPlayingAudio;
        int pa = GetAppPriorityScore(a.processName);
        int pb = GetAppPriorityScore(b.processName);
        if (pa != pb) return pa > pb;
        int cmp = _wcsicmp(a.processName, b.processName);
        if (cmp != 0) return cmp < 0;
        return a.pid < b.pid;
    });

    if (!buffer || maxCount <= 0) return static_cast<int>(list.size());
    int n = std::min<int>(static_cast<int>(list.size()), maxCount);
    for (int i = 0; i < n; ++i) buffer[i] = list[i];
    return n;
}

MMM_API int __cdecl MMM_Start(const MMM_StartConfig* cfg, wchar_t* errBuf, int errBufChars) {
    return AudioEngine::Instance().Start(cfg, errBuf, errBufChars);
}

MMM_API int __cdecl MMM_UpdateMusicSource(int musicSourceMode, uint32_t targetPid, const wchar_t* loopbackDeviceId, wchar_t* errBuf, int errBufChars) {
    return AudioEngine::Instance().UpdateMusicSource(musicSourceMode, targetPid, loopbackDeviceId, errBuf, errBufChars);
}

MMM_API void __cdecl MMM_Stop() {
    AudioEngine::Instance().Stop();
}

MMM_API void __cdecl MMM_SetMixParams(int mixMode, float micGain, float musicGain, int duckingEnabled, float duckingAmount, float duckingThreshold) {
    AudioEngine::Instance().SetMixParams(mixMode, micGain, musicGain, duckingEnabled, duckingAmount, duckingThreshold);
}

MMM_API void __cdecl MMM_SetDuckingTiming(int holdMs, int releaseMs) {
    AudioEngine::Instance().SetDuckingTiming(holdMs, releaseMs);
}

struct SavedSessionVol {
    float volume = 1.0f;
    BOOL muted = FALSE;
};

static std::mutex gVolMutex;
static std::map<uint32_t, SavedSessionVol> gSavedSessionOrigVol;
static uint32_t gControlledRootPid = 0;
static float gLastAppliedVol = -1.0f;
static bool gLastAppliedHardMute = false;
static int gLastMatchedCount = 0;
static ULONGLONG gLastApplyTick = 0;

static void RestoreProcessTreeVolumesInternal(uint32_t onlyRootPid) {
    if (gSavedSessionOrigVol.empty()) {
        if (onlyRootPid == 0) gControlledRootPid = 0;
        return;
    }

    ScopedCom com(COINIT_MULTITHREADED);
    const auto snapMap = BuildProcessSnapshotMap();
    ComPtr<IMMDeviceEnumerator> enumerator;
    if (SUCCEEDED(CoCreateInstance(__uuidof(MMDeviceEnumerator), nullptr, CLSCTX_ALL, IID_PPV_ARGS(&enumerator)))) {
        ComPtr<IMMDeviceCollection> coll;
        if (SUCCEEDED(enumerator->EnumAudioEndpoints(eRender, DEVICE_STATE_ACTIVE, &coll)) && coll) {
            UINT devCount = 0;
            coll->GetCount(&devCount);
            for (UINT i = 0; i < devCount; ++i) {
                ComPtr<IMMDevice> dev;
                if (FAILED(coll->Item(i, &dev)) || !dev) continue;
                ComPtr<IAudioSessionManager2> mgr;
                if (FAILED(dev->Activate(__uuidof(IAudioSessionManager2), CLSCTX_ALL, nullptr, reinterpret_cast<void**>(mgr.GetAddressOf())))) continue;
                ComPtr<IAudioSessionEnumerator> sessions;
                if (FAILED(mgr->GetSessionEnumerator(&sessions)) || !sessions) continue;
                int sCount = 0;
                sessions->GetCount(&sCount);
                for (int s = 0; s < sCount; ++s) {
                    ComPtr<IAudioSessionControl> ctl;
                    if (FAILED(sessions->GetSession(s, &ctl)) || !ctl) continue;
                    ComPtr<IAudioSessionControl2> ctl2;
                    if (FAILED(ctl.As(&ctl2))) continue;
                    DWORD spid = 0;
                    if (FAILED(ctl2->GetProcessId(&spid)) || spid == 0) continue;
                    uint32_t sRoot = FindSameExeRootPid(spid, snapMap);
                    if (onlyRootPid != 0 && sRoot != onlyRootPid) continue;
                    auto it = gSavedSessionOrigVol.find(sRoot);
                    if (it == gSavedSessionOrigVol.end()) continue;
                    ComPtr<ISimpleAudioVolume> vol;
                    if (SUCCEEDED(ctl.As(&vol)) && vol) {
                        vol->SetMasterVolume(it->second.volume, nullptr);
                        vol->SetMute(it->second.muted, nullptr);
                    }
                }
            }
        }
    }

    if (onlyRootPid == 0) {
        gSavedSessionOrigVol.clear();
        gControlledRootPid = 0;
        gLastAppliedVol = -1.0f;
        gLastAppliedHardMute = false;
        gLastMatchedCount = 0;
    } else {
        gSavedSessionOrigVol.erase(onlyRootPid);
        if (gControlledRootPid == onlyRootPid) {
            gControlledRootPid = 0;
            gLastAppliedVol = -1.0f;
            gLastAppliedHardMute = false;
            gLastMatchedCount = 0;
        }
    }
}

MMM_API int __cdecl MMM_SetProcessTreeVolume(uint32_t rootPid, float volumeScalar) {
    if (rootPid == 0) {
        MMM_RestoreProcessTreeVolumes();
        return 0;
    }
    const bool hardMute = (volumeScalar <= 0.00001f);
    const float clamped = hardMute ? 0.0f : std::max(0.0004f, std::min(1.0f, volumeScalar));

    std::lock_guard<std::mutex> lock(gVolMutex);
    ULONGLONG nowTick = GetTickCount64();
    if (gControlledRootPid == rootPid && gLastMatchedCount > 0 &&
        gLastAppliedHardMute == hardMute && std::fabs(gLastAppliedVol - clamped) < 0.0002f &&
        (nowTick - gLastApplyTick) < 800ULL) {
        return gLastMatchedCount;
    }
    if (gControlledRootPid != 0 && gControlledRootPid != rootPid) {
        RestoreProcessTreeVolumesInternal(gControlledRootPid);
    }

    ScopedCom com(COINIT_MULTITHREADED);
    const auto snapMap = BuildProcessSnapshotMap();
    uint32_t targetRoot = FindSameExeRootPid(rootPid, snapMap);

    ComPtr<IMMDeviceEnumerator> enumerator;
    if (FAILED(CoCreateInstance(__uuidof(MMDeviceEnumerator), nullptr, CLSCTX_ALL, IID_PPV_ARGS(&enumerator)))) {
        return 0;
    }
    ComPtr<IMMDeviceCollection> coll;
    if (FAILED(enumerator->EnumAudioEndpoints(eRender, DEVICE_STATE_ACTIVE, &coll)) || !coll) {
        return 0;
    }

    int matched = 0;
    UINT devCount = 0;
    coll->GetCount(&devCount);
    for (UINT i = 0; i < devCount; ++i) {
        ComPtr<IMMDevice> dev;
        if (FAILED(coll->Item(i, &dev)) || !dev) continue;
        ComPtr<IAudioSessionManager2> mgr;
        if (FAILED(dev->Activate(__uuidof(IAudioSessionManager2), CLSCTX_ALL, nullptr, reinterpret_cast<void**>(mgr.GetAddressOf())))) continue;
        ComPtr<IAudioSessionEnumerator> sessions;
        if (FAILED(mgr->GetSessionEnumerator(&sessions)) || !sessions) continue;
        int sCount = 0;
        sessions->GetCount(&sCount);
        for (int s = 0; s < sCount; ++s) {
            ComPtr<IAudioSessionControl> ctl;
            if (FAILED(sessions->GetSession(s, &ctl)) || !ctl) continue;
            ComPtr<IAudioSessionControl2> ctl2;
            if (FAILED(ctl.As(&ctl2))) continue;
            DWORD spid = 0;
            if (FAILED(ctl2->GetProcessId(&spid)) || spid == 0) continue;
            uint32_t sRoot = FindSameExeRootPid(spid, snapMap);
            if (sRoot != targetRoot && spid != rootPid) continue;

            ComPtr<ISimpleAudioVolume> vol;
            if (FAILED(ctl.As(&vol)) || !vol) continue;

            if (gSavedSessionOrigVol.find(sRoot) == gSavedSessionOrigVol.end()) {
                SavedSessionVol sv;
                if (FAILED(vol->GetMasterVolume(&sv.volume))) sv.volume = 1.0f;
                if (FAILED(vol->GetMute(&sv.muted))) sv.muted = FALSE;
                gSavedSessionOrigVol[sRoot] = sv;
            }
            if (hardMute) {
                vol->SetMasterVolume(0.0f, nullptr);
                if (SUCCEEDED(vol->SetMute(TRUE, nullptr))) {
                    ++matched;
                    gControlledRootPid = sRoot;
                }
            } else {
                vol->SetMute(FALSE, nullptr);
                if (SUCCEEDED(vol->SetMasterVolume(clamped, nullptr))) {
                    ++matched;
                    gControlledRootPid = sRoot;
                }
            }
        }
    }
    gLastAppliedVol = clamped;
    gLastAppliedHardMute = hardMute;
    gLastMatchedCount = matched;
    gLastApplyTick = nowTick;
    return matched;
}

MMM_API void __cdecl MMM_RestoreProcessTreeVolumes() {
    std::lock_guard<std::mutex> lock(gVolMutex);
    RestoreProcessTreeVolumesInternal(0);
    AudioEngine::Instance().SetExternalCompGain(1.0f);
}

MMM_API void __cdecl MMM_SetExternalCompGain(float compGain) {
    AudioEngine::Instance().SetExternalCompGain(compGain);
}

MMM_API void __cdecl MMM_SetDspOptions(int noiseGateEnabled, int musicBoostEnabled) {
    AudioEngine::Instance().SetDspOptions(noiseGateEnabled, musicBoostEnabled);
}

MMM_API void __cdecl MMM_SetNoiseGateStrength(float strength) {
    AudioEngine::Instance().SetNoiseGateStrength(strength);
}

MMM_API void __cdecl MMM_SetLimiterParams(int enabled, float thresholdDb) {
    AudioEngine::Instance().SetLimiterParams(enabled, thresholdDb);
}

MMM_API void __cdecl MMM_SetEqParams(int enabled, const float* bandGainsDb20, float preampDb, float stereoWidth) {
    AudioEngine::Instance().SetEqParams(enabled, bandGainsDb20, preampDb, stereoWidth);
}

MMM_API void __cdecl MMM_SetMicFx(int preset, float intensity) {
    AudioEngine::Instance().SetMicFx(preset, intensity);
}

MMM_API void __cdecl MMM_SetMicMute(int muted) {
    AudioEngine::Instance().SetMicMute(muted);
}

MMM_API int __cdecl MMM_GetMicMute() {
    return AudioEngine::Instance().GetMicMute();
}

MMM_API void __cdecl MMM_SetMasterGain(float masterGain) {
    AudioEngine::Instance().SetMasterGain(masterGain);
}

MMM_API void __cdecl MMM_SetMasterMute(int muted) {
    AudioEngine::Instance().SetMasterMute(muted);
}

MMM_API void __cdecl MMM_SetLoopbackToAir(int onAir) {
    AudioEngine::Instance().SetLoopbackToAir(onAir);
}

MMM_API int __cdecl MMM_GetLoopbackToAir() {
    return AudioEngine::Instance().GetLoopbackToAir();
}

MMM_API int __cdecl MMM_GetMasterMute() {
    return AudioEngine::Instance().GetMasterMute();
}

MMM_API void __cdecl MMM_SetMonitorParams(float monitorGain, int monitorMicEnabled) {
    AudioEngine::Instance().SetMonitorParams(monitorGain, monitorMicEnabled);
}

MMM_API void __cdecl MMM_SetMonitorFollowDuck(int followDuck) {
    AudioEngine::Instance().SetMonitorFollowDuck(followDuck);
}

MMM_API int __cdecl MMM_UpdateMonitorDevice(const wchar_t* monitorDeviceId) {
    return AudioEngine::Instance().UpdateMonitorDevice(monitorDeviceId);
}

MMM_API int __cdecl MMM_DeckPlayFile(int slotIndex, const wchar_t* filePath, int startPositionMs, int loop, wchar_t* errBuf, int errBufChars) {
    return AudioEngine::Instance().DeckPlayFile(slotIndex, filePath, startPositionMs, loop, errBuf, errBufChars);
}

MMM_API int __cdecl MMM_DeckPlayFileEx(int slotIndex, const wchar_t* filePath, int startPositionMs, int loop, float trackGain, int crossfadeMs, wchar_t* errBuf, int errBufChars) {
    return AudioEngine::Instance().DeckPlayFileEx(slotIndex, filePath, startPositionMs, loop, trackGain, crossfadeMs, errBuf, errBufChars);
}

MMM_API int __cdecl MMM_DeckPlayFileTrim(int slotIndex, const wchar_t* filePath, int startPositionMs, int endPositionMs, int loop, float trackGain, int crossfadeMs, wchar_t* errBuf, int errBufChars) {
    return AudioEngine::Instance().DeckPlayFileTrim(slotIndex, filePath, startPositionMs, endPositionMs, loop, trackGain, crossfadeMs, errBuf, errBufChars);
}

MMM_API void __cdecl MMM_DeckSetTrimRange(int startPositionMs, int endPositionMs) {
    AudioEngine::Instance().DeckSetTrimRange(startPositionMs, endPositionMs);
}

MMM_API void __cdecl MMM_DeckSetTrackGain(float trackGain) {
    AudioEngine::Instance().DeckSetTrackGain(trackGain);
}

MMM_API int __cdecl MMM_DeckFadeOutStop(int fadeMs) {
    return AudioEngine::Instance().DeckFadeOutStop(fadeMs);
}

MMM_API int __cdecl MMM_SfxPlayFile(int tagId, const wchar_t* filePath, float gain, wchar_t* errBuf, int errBufChars) {
    return AudioEngine::Instance().SfxPlayFile(tagId, filePath, gain, errBuf, errBufChars);
}

MMM_API int __cdecl MMM_SfxGetActiveTag() {
    return AudioEngine::Instance().SfxGetActiveTag();
}

MMM_API void __cdecl MMM_SfxStopAll() {
    AudioEngine::Instance().SfxStopAll();
}

MMM_API int __cdecl MMM_AnalyzeTrackLoudness(const wchar_t* filePath, float* outLufs, float* outGainLinear, float* outPeak) {
    if (outLufs) *outLufs = -14.0f;
    if (outGainLinear) *outGainLinear = 1.0f;
    if (outPeak) *outPeak = 0.0f;
    if (!filePath || !*filePath) return 0;

    ScopedCom com(COINIT_MULTITHREADED);
    HRESULT hrMf = MFStartup(MF_VERSION, MFSTARTUP_NOSOCKET);
    if (FAILED(hrMf)) return 0;

    int ok = 0;
    ComPtr<IMFSourceReader> reader;
    HRESULT hr = MFCreateSourceReaderFromURL(filePath, nullptr, &reader);
    if (SUCCEEDED(hr) && reader) {
        reader->SetStreamSelection(static_cast<DWORD>(MF_SOURCE_READER_ALL_STREAMS), FALSE);
        hr = reader->SetStreamSelection(static_cast<DWORD>(MF_SOURCE_READER_FIRST_AUDIO_STREAM), TRUE);

        bool usePcm16 = false;
        if (SUCCEEDED(hr)) {
            ComPtr<IMFMediaType> partial;
            if (SUCCEEDED(MFCreateMediaType(&partial))) {
                partial->SetGUID(MF_MT_MAJOR_TYPE, MFMediaType_Audio);
                partial->SetGUID(MF_MT_SUBTYPE, MFAudioFormat_Float);
                hr = reader->SetCurrentMediaType(static_cast<DWORD>(MF_SOURCE_READER_FIRST_AUDIO_STREAM), nullptr, partial.Get());
                if (FAILED(hr)) {
                    partial->SetGUID(MF_MT_SUBTYPE, MFAudioFormat_PCM);
                    partial->SetUINT32(MF_MT_AUDIO_BITS_PER_SAMPLE, 16);
                    hr = reader->SetCurrentMediaType(static_cast<DWORD>(MF_SOURCE_READER_FIRST_AUDIO_STREAM), nullptr, partial.Get());
                    if (SUCCEEDED(hr)) usePcm16 = true;
                }
            }
        }

        if (SUCCEEDED(hr)) {
            uint32_t srcRate = 48000, srcCh = 2;
            ComPtr<IMFMediaType> actual;
            if (SUCCEEDED(reader->GetCurrentMediaType(static_cast<DWORD>(MF_SOURCE_READER_FIRST_AUDIO_STREAM), &actual)) && actual) {
                actual->GetUINT32(MF_MT_AUDIO_SAMPLES_PER_SECOND, &srcRate);
                actual->GetUINT32(MF_MT_AUDIO_NUM_CHANNELS, &srcCh);
            }
            if (srcRate == 0) srcRate = 48000;
            if (srcCh == 0) srcCh = 2;

            LONGLONG dur100ns = 0;
            PROPVARIANT var{};
            if (SUCCEEDED(reader->GetPresentationAttribute(static_cast<DWORD>(MF_SOURCE_READER_MEDIASOURCE), MF_PD_DURATION, &var))) {
                if (var.vt == VT_UI8) dur100ns = static_cast<LONGLONG>(var.uhVal.QuadPart);
                else if (var.vt == VT_I8) dur100ns = var.hVal.QuadPart;
                PropVariantClear(&var);
            }
            int durMs = (dur100ns > 0) ? static_cast<int>(dur100ns / 10000LL) : 0;

            KWeightCascade kw;
            kw.Configure(srcRate);

            const size_t hopFrames = std::max<size_t>(1, srcRate / 10); // 100ms hop
            std::vector<double> hopEnergy;
            std::vector<uint64_t> hopCount;
            double curHopE = 0.0;
            uint64_t curHopN = 0;
            float maxPeak = 0.0f;

            auto feedSample = [&](IMFSample* sample) {
                if (!sample) return;
                ComPtr<IMFMediaBuffer> buf;
                if (FAILED(sample->ConvertToContiguousBuffer(&buf)) || !buf) return;
                BYTE* data = nullptr;
                DWORD maxLen = 0, curLen = 0;
                if (FAILED(buf->Lock(&data, &maxLen, &curLen)) || !data || curLen == 0) return;

                size_t bytesPerFrame = static_cast<size_t>(srcCh) * (usePcm16 ? sizeof(int16_t) : sizeof(float));
                size_t frames = (bytesPerFrame > 0) ? (curLen / bytesPerFrame) : 0;
                if (usePcm16) {
                    const int16_t* s = reinterpret_cast<const int16_t*>(data);
                    for (size_t f = 0; f < frames; ++f) {
                        float l = static_cast<float>(s[f * srcCh]) / 32768.0f;
                        float r = (srcCh > 1) ? (static_cast<float>(s[f * srcCh + 1]) / 32768.0f) : l;
                        maxPeak = std::max(maxPeak, std::max(std::fabs(l), std::fabs(r)));
                        curHopE += kw.ProcessEnergy(l, r);
                        if (++curHopN >= hopFrames) {
                            hopEnergy.push_back(curHopE);
                            hopCount.push_back(curHopN);
                            curHopE = 0.0;
                            curHopN = 0;
                        }
                    }
                } else {
                    const float* s = reinterpret_cast<const float*>(data);
                    for (size_t f = 0; f < frames; ++f) {
                        float l = s[f * srcCh];
                        float r = (srcCh > 1) ? s[f * srcCh + 1] : l;
                        if (!std::isfinite(l)) l = 0.0f;
                        if (!std::isfinite(r)) r = 0.0f;
                        maxPeak = std::max(maxPeak, std::max(std::fabs(l), std::fabs(r)));
                        curHopE += kw.ProcessEnergy(l, r);
                        if (++curHopN >= hopFrames) {
                            hopEnergy.push_back(curHopE);
                            hopCount.push_back(curHopN);
                            curHopE = 0.0;
                            curHopN = 0;
                        }
                    }
                }
                buf->Unlock();
            };

            if (durMs > 600000 && dur100ns > 0) {
                // Fast sparse sampling: 30 windows x 2 seconds for long >10min DJ mixes
                const int windows = 30;
                for (int w = 0; w < windows; ++w) {
                    LONGLONG pos100 = (dur100ns * w) / windows;
                    PROPVARIANT pos{};
                    pos.vt = VT_I8;
                    pos.hVal.QuadPart = pos100;
                    if (FAILED(reader->SetCurrentPosition(GUID_NULL, pos))) continue;
                    kw.stage1.Reset();
                    kw.stage2.Reset();
                    uint64_t readFrames = 0;
                    size_t beforeHops = hopCount.size();
                    while (hopCount.size() - beforeHops < 20 && readFrames < 40) {
                        DWORD sIdx = 0, flags = 0;
                        LONGLONG ts = 0;
                        ComPtr<IMFSample> sample;
                        if (FAILED(reader->ReadSample(static_cast<DWORD>(MF_SOURCE_READER_FIRST_AUDIO_STREAM), 0, &sIdx, &flags, &ts, &sample))) break;
                        if (flags & MF_SOURCE_READERF_ENDOFSTREAM) break;
                        if (flags & MF_SOURCE_READERF_CURRENTMEDIATYPECHANGED) {
                            ComPtr<IMFMediaType> newActual;
                            if (SUCCEEDED(reader->GetCurrentMediaType(static_cast<DWORD>(MF_SOURCE_READER_FIRST_AUDIO_STREAM), &newActual)) && newActual) {
                                uint32_t nr = srcRate, nc = srcCh;
                                newActual->GetUINT32(MF_MT_AUDIO_SAMPLES_PER_SECOND, &nr);
                                newActual->GetUINT32(MF_MT_AUDIO_NUM_CHANNELS, &nc);
                                if (nr > 0) srcRate = nr;
                                if (nc > 0) srcCh = nc;
                            }
                        }
                        if (sample) feedSample(sample.Get());
                        ++readFrames;
                    }
                }
            } else {
                while (true) {
                    DWORD sIdx = 0, flags = 0;
                    LONGLONG ts = 0;
                    ComPtr<IMFSample> sample;
                    if (FAILED(reader->ReadSample(static_cast<DWORD>(MF_SOURCE_READER_FIRST_AUDIO_STREAM), 0, &sIdx, &flags, &ts, &sample))) break;
                    if (flags & MF_SOURCE_READERF_ENDOFSTREAM) break;
                    if (flags & MF_SOURCE_READERF_CURRENTMEDIATYPECHANGED) {
                        ComPtr<IMFMediaType> newActual;
                        if (SUCCEEDED(reader->GetCurrentMediaType(static_cast<DWORD>(MF_SOURCE_READER_FIRST_AUDIO_STREAM), &newActual)) && newActual) {
                            uint32_t nr = srcRate, nc = srcCh;
                            newActual->GetUINT32(MF_MT_AUDIO_SAMPLES_PER_SECOND, &nr);
                            newActual->GetUINT32(MF_MT_AUDIO_NUM_CHANNELS, &nc);
                            if (nr > 0) srcRate = nr;
                            if (nc > 0) srcCh = nc;
                        }
                    }
                    if (sample) feedSample(sample.Get());
                }
            }

            if (curHopN >= (hopFrames / 4)) {
                hopEnergy.push_back(curHopE);
                hopCount.push_back(curHopN);
            }

            // Build 400ms gating blocks (4 consecutive 100ms hops) and apply EBU R128 dual gating
            std::vector<double> blockMeanSq;
            if (hopEnergy.size() >= 4) {
                for (size_t i = 0; i + 3 < hopEnergy.size(); ++i) {
                    double e = hopEnergy[i] + hopEnergy[i + 1] + hopEnergy[i + 2] + hopEnergy[i + 3];
                    uint64_t n = hopCount[i] + hopCount[i + 1] + hopCount[i + 2] + hopCount[i + 3];
                    if (n > 0) blockMeanSq.push_back(e / static_cast<double>(n));
                }
            } else if (!hopEnergy.empty()) {
                double e = 0.0; uint64_t n = 0;
                for (size_t i = 0; i < hopEnergy.size(); ++i) { e += hopEnergy[i]; n += hopCount[i]; }
                if (n > 0) blockMeanSq.push_back(e / static_cast<double>(n));
            }

            if (!blockMeanSq.empty()) {
                // Absolute gate: -70 LUFS -> meanSq >= 10^((-70 + 0.691) / 10)
                const double absGate = std::pow(10.0, (-70.0 + 0.691) / 10.0);
                double absSum = 0.0;
                size_t absCnt = 0;
                for (double z : blockMeanSq) {
                    if (z > absGate) { absSum += z; ++absCnt; }
                }
                double gatedMean = 0.0;
                if (absCnt > 0) {
                    double ungatedLufs = -0.691 + 10.0 * std::log10(absSum / static_cast<double>(absCnt));
                    double relGate = std::pow(10.0, ((ungatedLufs - 10.0) + 0.691) / 10.0);
                    double relSum = 0.0;
                    size_t relCnt = 0;
                    for (double z : blockMeanSq) {
                        if (z > absGate && z > relGate) { relSum += z; ++relCnt; }
                    }
                    gatedMean = (relCnt > 0) ? (relSum / static_cast<double>(relCnt)) : (absSum / static_cast<double>(absCnt));
                }
                float lufs = (gatedMean > 1e-12)
                    ? static_cast<float>(-0.691 + 10.0 * std::log10(gatedMean))
                    : -60.0f;
                lufs = std::max(-60.0f, std::min(0.0f, lufs));
                float gainDb = std::max(-12.0f, std::min(12.0f, -14.0f - lufs));
                float gainLin = std::pow(10.0f, gainDb / 20.0f);
                if (outLufs) *outLufs = lufs;
                if (outGainLinear) *outGainLinear = gainLin;
                if (outPeak) *outPeak = maxPeak;
                ok = 1;
            }
        }
    }

    MFShutdown();
    return ok;
}

MMM_API int __cdecl MMM_RecStart(const wchar_t* filePath, int bitrateBps, wchar_t* errBuf, int errBufChars) {
    return AudioEngine::Instance().RecStart(filePath, bitrateBps, errBuf, errBufChars);
}

MMM_API void __cdecl MMM_RecStop() {
    AudioEngine::Instance().RecStop();
}

MMM_API int __cdecl MMM_DeckSeek(int positionMs) {
    return AudioEngine::Instance().DeckSeek(positionMs);
}

MMM_API void __cdecl MMM_DeckSetPaused(int paused) {
    AudioEngine::Instance().DeckSetPaused(paused);
}

MMM_API void __cdecl MMM_DeckStop() {
    AudioEngine::Instance().DeckStop();
}

MMM_API void __cdecl MMM_DeckRemapAfterSlotRemoved(int removedSlotIndex) {
    AudioEngine::Instance().DeckRemapAfterSlotRemoved(removedSlotIndex);
}

MMM_API void __cdecl MMM_DeckRemapAfterSlotMoved(int fromSlotIndex, int toSlotIndex) {
    AudioEngine::Instance().DeckRemapAfterSlotMoved(fromSlotIndex, toSlotIndex);
}

MMM_API void __cdecl MMM_DeckSetLoop(int loop) {
    AudioEngine::Instance().DeckSetLoop(loop);
}

MMM_API int __cdecl MMM_PflPlayFile(int slotIndex, const wchar_t* filePath, int startPositionMs, const wchar_t* monitorDeviceId, float gain, wchar_t* errBuf, int errBufChars) {
    return AudioEngine::Instance().PflPlayFile(slotIndex, filePath, startPositionMs, monitorDeviceId, gain, errBuf, errBufChars);
}

MMM_API int __cdecl MMM_PflSeek(int positionMs) {
    return AudioEngine::Instance().PflSeek(positionMs);
}

MMM_API void __cdecl MMM_PflStop() {
    AudioEngine::Instance().PflStop();
}

MMM_API void __cdecl MMM_PflSetGain(float gain) {
    AudioEngine::Instance().PflSetGain(gain);
}

MMM_API void __cdecl MMM_PflRemapAfterSlotRemoved(int removedSlotIndex) {
    AudioEngine::Instance().PflRemapAfterSlotRemoved(removedSlotIndex);
}

MMM_API void __cdecl MMM_PflRemapAfterSlotMoved(int fromSlotIndex, int toSlotIndex) {
    AudioEngine::Instance().PflRemapAfterSlotMoved(fromSlotIndex, toSlotIndex);
}

MMM_API int __cdecl MMM_ProbeAudioDurationMs(const wchar_t* filePath) {
    if (!filePath || !*filePath) return 0;
    ScopedCom com(COINIT_MULTITHREADED);
    HRESULT hrMf = MFStartup(MF_VERSION, MFSTARTUP_NOSOCKET);
    if (FAILED(hrMf)) return 0;

    int durMs = 0;
    ComPtr<IMFSourceReader> reader;
    if (SUCCEEDED(MFCreateSourceReaderFromURL(filePath, nullptr, &reader)) && reader) {
        PROPVARIANT var{};
        if (SUCCEEDED(reader->GetPresentationAttribute(static_cast<DWORD>(MF_SOURCE_READER_MEDIASOURCE), MF_PD_DURATION, &var))) {
            if (var.vt == VT_UI8) durMs = static_cast<int>(var.uhVal.QuadPart / 10000ULL);
            else if (var.vt == VT_I8) durMs = static_cast<int>(var.hVal.QuadPart / 10000LL);
            PropVariantClear(&var);
        }
    }
    MFShutdown();
    return durMs > 0 ? durMs : 0;
}

MMM_API int __cdecl MMM_ExtractWaveformPeaks(const wchar_t* filePath, float* outPeaks, int peakCount, int* outDurationMs) {
    if (outDurationMs) *outDurationMs = 0;
    if (!filePath || !*filePath || !outPeaks || peakCount < 16) return 0;
    if (peakCount > 512) peakCount = 512;
    std::fill(outPeaks, outPeaks + peakCount, 0.0f);

    ScopedCom com(COINIT_MULTITHREADED);
    HRESULT hrMf = MFStartup(MF_VERSION, MFSTARTUP_NOSOCKET);
    if (FAILED(hrMf)) return 0;

    int resultCount = 0;
    ComPtr<IMFSourceReader> reader;
    HRESULT hr = MFCreateSourceReaderFromURL(filePath, nullptr, &reader);
    if (SUCCEEDED(hr) && reader) {
        reader->SetStreamSelection(static_cast<DWORD>(MF_SOURCE_READER_ALL_STREAMS), FALSE);
        hr = reader->SetStreamSelection(static_cast<DWORD>(MF_SOURCE_READER_FIRST_AUDIO_STREAM), TRUE);

        bool usePcm16 = false;
        if (SUCCEEDED(hr)) {
            ComPtr<IMFMediaType> partial;
            hr = MFCreateMediaType(&partial);
            if (SUCCEEDED(hr)) {
                partial->SetGUID(MF_MT_MAJOR_TYPE, MFMediaType_Audio);
                partial->SetGUID(MF_MT_SUBTYPE, MFAudioFormat_PCM);
                partial->SetUINT32(MF_MT_AUDIO_BITS_PER_SAMPLE, 16);
                hr = reader->SetCurrentMediaType(static_cast<DWORD>(MF_SOURCE_READER_FIRST_AUDIO_STREAM), nullptr, partial.Get());
                if (SUCCEEDED(hr)) {
                    usePcm16 = true;
                } else {
                    partial->SetGUID(MF_MT_SUBTYPE, MFAudioFormat_Float);
                    partial->DeleteItem(MF_MT_AUDIO_BITS_PER_SAMPLE);
                    hr = reader->SetCurrentMediaType(static_cast<DWORD>(MF_SOURCE_READER_FIRST_AUDIO_STREAM), nullptr, partial.Get());
                }
            }
        }

        if (SUCCEEDED(hr)) {
            uint32_t srcRate = 48000;
            uint32_t srcCh = 2;
            ComPtr<IMFMediaType> actual;
            if (SUCCEEDED(reader->GetCurrentMediaType(static_cast<DWORD>(MF_SOURCE_READER_FIRST_AUDIO_STREAM), &actual)) && actual) {
                actual->GetUINT32(MF_MT_AUDIO_SAMPLES_PER_SECOND, &srcRate);
                actual->GetUINT32(MF_MT_AUDIO_NUM_CHANNELS, &srcCh);
            }
            if (srcRate == 0) srcRate = 48000;
            if (srcCh == 0) srcCh = 2;

            LONGLONG dur100ns = 0;
            PROPVARIANT var{};
            if (SUCCEEDED(reader->GetPresentationAttribute(static_cast<DWORD>(MF_SOURCE_READER_MEDIASOURCE), MF_PD_DURATION, &var))) {
                if (var.vt == VT_UI8) dur100ns = static_cast<LONGLONG>(var.uhVal.QuadPart);
                else if (var.vt == VT_I8) dur100ns = var.hVal.QuadPart;
                PropVariantClear(&var);
            }
            int durMs = (dur100ns > 0) ? static_cast<int>(dur100ns / 10000LL) : 0;
            if (outDurationMs) *outDurationMs = durMs;

            auto computeSamplePeak = [&](IMFSample* sample) -> float {
                if (!sample) return 0.0f;
                ComPtr<IMFMediaBuffer> buf;
                if (FAILED(sample->ConvertToContiguousBuffer(&buf)) || !buf) return 0.0f;
                BYTE* data = nullptr;
                DWORD maxLen = 0, curLen = 0;
                if (FAILED(buf->Lock(&data, &maxLen, &curLen)) || !data || curLen == 0) return 0.0f;

                float peak = 0.0f;
                if (usePcm16) {
                    size_t n = curLen / sizeof(int16_t);
                    const int16_t* s = reinterpret_cast<const int16_t*>(data);
                    for (size_t i = 0; i < n; i += 4) {
                        int32_t v = s[i];
                        if (v < 0) v = -v;
                        float fv = static_cast<float>(v) / 32768.0f;
                        if (fv > peak) peak = fv;
                    }
                } else {
                    size_t n = curLen / sizeof(float);
                    const float* s = reinterpret_cast<const float*>(data);
                    for (size_t i = 0; i < n; i += 4) {
                        float fv = std::fabs(s[i]);
                        if (std::isfinite(fv) && fv > peak) peak = fv;
                    }
                }
                buf->Unlock();
                return peak;
            };

            // Accumulate RMS energy per bucket so loud mastered EDM/DJ tracks still show clear intro/breakdown/drop dynamics
            std::vector<double> bucketSumSq(peakCount, 0.0);
            std::vector<uint64_t> bucketCount(peakCount, 0);

            auto accumulateSampleIntoBuckets = [&](IMFSample* sample, LONGLONG ts, uint64_t& frameCursor) {
                if (!sample) return;
                ComPtr<IMFMediaBuffer> buf;
                if (FAILED(sample->ConvertToContiguousBuffer(&buf)) || !buf) return;
                BYTE* data = nullptr;
                DWORD maxLen = 0, curLen = 0;
                if (FAILED(buf->Lock(&data, &maxLen, &curLen)) || !data || curLen == 0) return;

                size_t bytesPerFrame = static_cast<size_t>(srcCh) * (usePcm16 ? sizeof(int16_t) : sizeof(float));
                if (bytesPerFrame == 0) { buf->Unlock(); return; }
                size_t frames = curLen / bytesPerFrame;
                if (frames == 0) { buf->Unlock(); return; }

                LONGLONG baseTs = (ts >= 0) ? ts : static_cast<LONGLONG>((frameCursor * 10000000ULL) / srcRate);
                size_t step = (frames > 2048) ? 8 : 4;

                if (usePcm16) {
                    const int16_t* s = reinterpret_cast<const int16_t*>(data);
                    for (size_t f = 0; f < frames; f += step) {
                        float fv = static_cast<float>(s[f * srcCh]) / 32768.0f;
                        if (srcCh > 1) {
                            float fvr = static_cast<float>(s[f * srcCh + 1]) / 32768.0f;
                            fv = 0.5f * (fv + fvr);
                        }
                        LONGLONG fTs = baseTs + static_cast<LONGLONG>((static_cast<uint64_t>(f) * 10000000ULL) / srcRate);
                        int bucket = static_cast<int>((fTs * peakCount) / dur100ns);
                        if (bucket < 0) bucket = 0;
                        if (bucket >= peakCount) bucket = peakCount - 1;
                        bucketSumSq[bucket] += static_cast<double>(fv) * static_cast<double>(fv);
                        bucketCount[bucket] += 1;
                    }
                } else {
                    const float* s = reinterpret_cast<const float*>(data);
                    for (size_t f = 0; f < frames; f += step) {
                        float fv = s[f * srcCh];
                        if (!std::isfinite(fv)) fv = 0.0f;
                        if (srcCh > 1) {
                            float fvr = s[f * srcCh + 1];
                            if (std::isfinite(fvr)) fv = 0.5f * (fv + fvr);
                        }
                        LONGLONG fTs = baseTs + static_cast<LONGLONG>((static_cast<uint64_t>(f) * 10000000ULL) / srcRate);
                        int bucket = static_cast<int>((fTs * peakCount) / dur100ns);
                        if (bucket < 0) bucket = 0;
                        if (bucket >= peakCount) bucket = peakCount - 1;
                        bucketSumSq[bucket] += static_cast<double>(fv) * static_cast<double>(fv);
                        bucketCount[bucket] += 1;
                    }
                }

                frameCursor += frames;
                buf->Unlock();
            };

            if (durMs > 600000 && dur100ns > 0) {
                // Fast sparse seek sampling for >10 min mixes so extraction stays near-instant
                for (int b = 0; b < peakCount; ++b) {
                    LONGLONG targetPos = (dur100ns * b) / peakCount;
                    PROPVARIANT pos{};
                    pos.vt = VT_I8;
                    pos.hVal.QuadPart = targetPos;
                    if (FAILED(reader->SetCurrentPosition(GUID_NULL, pos))) continue;
                    float bucketPeak = 0.0f;
                    for (int r = 0; r < 2; ++r) {
                        DWORD streamIdx = 0, flags = 0;
                        LONGLONG ts = 0;
                        ComPtr<IMFSample> sample;
                        if (FAILED(reader->ReadSample(static_cast<DWORD>(MF_SOURCE_READER_FIRST_AUDIO_STREAM), 0, &streamIdx, &flags, &ts, &sample))) break;
                        if (flags & MF_SOURCE_READERF_ENDOFSTREAM) break;
                        if (flags & MF_SOURCE_READERF_CURRENTMEDIATYPECHANGED) {
                            ComPtr<IMFMediaType> newActual;
                            if (SUCCEEDED(reader->GetCurrentMediaType(static_cast<DWORD>(MF_SOURCE_READER_FIRST_AUDIO_STREAM), &newActual)) && newActual) {
                                uint32_t nr = srcRate, nc = srcCh;
                                newActual->GetUINT32(MF_MT_AUDIO_SAMPLES_PER_SECOND, &nr);
                                newActual->GetUINT32(MF_MT_AUDIO_NUM_CHANNELS, &nc);
                                if (nr > 0) srcRate = nr;
                                if (nc > 0) srcCh = nc;
                            }
                        }
                        float p = computeSamplePeak(sample.Get());
                        if (p > bucketPeak) bucketPeak = p;
                    }
                    outPeaks[b] = bucketPeak;
                }
            } else {
                // Single-pass accurate frame-level RMS extraction for normal songs (<=10 min)
                std::vector<float> fallbackPeaks;
                if (dur100ns <= 0) fallbackPeaks.reserve(8192);
                uint64_t frameCursor = 0;

                while (true) {
                    DWORD streamIdx = 0, flags = 0;
                    LONGLONG ts = 0;
                    ComPtr<IMFSample> sample;
                    if (FAILED(reader->ReadSample(static_cast<DWORD>(MF_SOURCE_READER_FIRST_AUDIO_STREAM), 0, &streamIdx, &flags, &ts, &sample))) break;
                    if (flags & MF_SOURCE_READERF_ENDOFSTREAM) break;
                    if (flags & MF_SOURCE_READERF_CURRENTMEDIATYPECHANGED) {
                        ComPtr<IMFMediaType> newActual;
                        if (SUCCEEDED(reader->GetCurrentMediaType(static_cast<DWORD>(MF_SOURCE_READER_FIRST_AUDIO_STREAM), &newActual)) && newActual) {
                            uint32_t nr = srcRate, nc = srcCh;
                            newActual->GetUINT32(MF_MT_AUDIO_SAMPLES_PER_SECOND, &nr);
                            newActual->GetUINT32(MF_MT_AUDIO_NUM_CHANNELS, &nc);
                            if (nr > 0) srcRate = nr;
                            if (nc > 0) srcCh = nc;
                        }
                    }
                    if (!sample) continue;

                    if (dur100ns > 0) {
                        accumulateSampleIntoBuckets(sample.Get(), ts, frameCursor);
                    } else {
                        fallbackPeaks.push_back(computeSamplePeak(sample.Get()));
                    }
                }

                if (dur100ns > 0) {
                    for (int i = 0; i < peakCount; ++i) {
                        if (bucketCount[i] > 0) {
                            outPeaks[i] = static_cast<float>(std::sqrt(bucketSumSq[i] / static_cast<double>(bucketCount[i])));
                        }
                    }
                } else if (!fallbackPeaks.empty()) {
                    size_t n = fallbackPeaks.size();
                    for (size_t i = 0; i < n; ++i) {
                        int bucket = static_cast<int>((i * static_cast<size_t>(peakCount)) / n);
                        if (bucket >= peakCount) bucket = peakCount - 1;
                        if (fallbackPeaks[i] > outPeaks[bucket]) outPeaks[bucket] = fallbackPeaks[i];
                    }
                }
            }

            float maxVal = 0.02f;
            for (int i = 0; i < peakCount; ++i) {
                if (outPeaks[i] > maxVal) maxVal = outPeaks[i];
            }
            for (int i = 0; i < peakCount; ++i) {
                float v = std::min(1.0f, std::max(0.0f, outPeaks[i] / maxVal));
                // Boost visual contrast between quiet breakdowns and heavy drops (Audition-style)
                v = std::pow(v, 1.35f);
                if (v < 0.06f) v = 0.06f;
                outPeaks[i] = v;
            }
            resultCount = peakCount;
        }
    }

    MFShutdown();
    return resultCount;
}

MMM_API int __cdecl MMM_EnsureDeviceMaxVolume(const wchar_t* deviceId) {
    if (!deviceId || !*deviceId) return 0;
    ScopedCom com(COINIT_MULTITHREADED);
    ComPtr<IMMDeviceEnumerator> enumerator;
    if (FAILED(CoCreateInstance(__uuidof(MMDeviceEnumerator), nullptr, CLSCTX_ALL, IID_PPV_ARGS(&enumerator)))) {
        return 0;
    }
    ComPtr<IMMDevice> dev;
    if (FAILED(enumerator->GetDevice(deviceId, &dev)) || !dev) {
        return 0;
    }
    ComPtr<IAudioEndpointVolume> epVol;
    if (FAILED(dev->Activate(__uuidof(IAudioEndpointVolume), CLSCTX_ALL, nullptr, reinterpret_cast<void**>(epVol.GetAddressOf()))) || !epVol) {
        return 0;
    }
    HRESULT r1 = epVol->SetMute(FALSE, nullptr);
    HRESULT r2 = epVol->SetMasterVolumeLevelScalar(1.0f, nullptr);
    return (SUCCEEDED(r1) && SUCCEEDED(r2)) ? 1 : 0;
}

MMM_API void __cdecl MMM_GetStatus(MMM_RuntimeStatus* outStatus) {
    AudioEngine::Instance().GetStatus(outStatus);
}

MMM_API int __cdecl MMM_GetDefaultDeviceId(int dataFlow, wchar_t* outId, int outIdChars) {
    if (!outId || outIdChars <= 0) return 0;
    outId[0] = L'\0';
    ScopedCom com(COINIT_MULTITHREADED);
    ComPtr<IMMDeviceEnumerator> enumerator;
    if (FAILED(CoCreateInstance(__uuidof(MMDeviceEnumerator), nullptr, CLSCTX_ALL, IID_PPV_ARGS(&enumerator)))) {
        return 0;
    }
    EDataFlow flow = (dataFlow == 1) ? eCapture : eRender;
    ComPtr<IMMDevice> dev;
    if (FAILED(enumerator->GetDefaultAudioEndpoint(flow, eConsole, &dev)) || !dev) {
        return 0;
    }
    std::wstring id = GetDeviceIdString(dev.Get());
    if (id.empty()) return 0;
    CopyWide(outId, static_cast<size_t>(outIdChars), id);
    return 1;
}

MMM_API int __cdecl MMM_SetDefaultDevice(const wchar_t* deviceId) {
    if (!deviceId || !*deviceId) return 0;
    ScopedCom com(COINIT_MULTITHREADED);

    ComPtr<IPolicyConfig> policy;
    HRESULT hr = CoCreateInstance(CLSID_CPolicyConfigClient, nullptr, CLSCTX_ALL, __uuidof(IPolicyConfig), reinterpret_cast<void**>(policy.GetAddressOf()));
    if (SUCCEEDED(hr) && policy) {
        HRESULT r1 = policy->SetDefaultEndpoint(deviceId, eConsole);
        HRESULT r2 = policy->SetDefaultEndpoint(deviceId, eMultimedia);
        HRESULT r3 = policy->SetDefaultEndpoint(deviceId, eCommunications);
        return (SUCCEEDED(r1) && SUCCEEDED(r2) && SUCCEEDED(r3)) ? 1 : 0;
    }

    ComPtr<IPolicyConfigVista> policyVista;
    hr = CoCreateInstance(CLSID_CPolicyConfigClient, nullptr, CLSCTX_ALL, __uuidof(IPolicyConfigVista), reinterpret_cast<void**>(policyVista.GetAddressOf()));
    if (SUCCEEDED(hr) && policyVista) {
        HRESULT r1 = policyVista->SetDefaultEndpoint(deviceId, eConsole);
        HRESULT r2 = policyVista->SetDefaultEndpoint(deviceId, eMultimedia);
        HRESULT r3 = policyVista->SetDefaultEndpoint(deviceId, eCommunications);
        return (SUCCEEDED(r1) && SUCCEEDED(r2) && SUCCEEDED(r3)) ? 1 : 0;
    }

    return 0;
}

MMM_API int __cdecl MMM_SetEndpointVisibility(const wchar_t* deviceId, int visible) {
    if (!deviceId || !*deviceId) return 0;
    ScopedCom com(COINIT_MULTITHREADED);

    ComPtr<IPolicyConfig> policy;
    HRESULT hr = CoCreateInstance(CLSID_CPolicyConfigClient, nullptr, CLSCTX_ALL, __uuidof(IPolicyConfig), reinterpret_cast<void**>(policy.GetAddressOf()));
    if (SUCCEEDED(hr) && policy) {
        return SUCCEEDED(policy->SetEndpointVisibility(deviceId, visible ? 1 : 0)) ? 1 : 0;
    }

    ComPtr<IPolicyConfigVista> policyVista;
    hr = CoCreateInstance(CLSID_CPolicyConfigClient, nullptr, CLSCTX_ALL, __uuidof(IPolicyConfigVista), reinterpret_cast<void**>(policyVista.GetAddressOf()));
    if (SUCCEEDED(hr) && policyVista) {
        return SUCCEEDED(policyVista->SetEndpointVisibility(deviceId, visible ? 1 : 0)) ? 1 : 0;
    }

    return 0;
}

MMM_API int __cdecl MMM_RunDspSelfTest(wchar_t* reportBuf, int reportBufChars) {
    const uint32_t sr = 48000;
    const uint32_t blk = 480; // 10ms block

    // --- Self-Test A: Mode Switch 0 (MicOnly) -> 1 (MicAndMusic) while speaking ---
    VoiceDuckingProcessor duck(sr);
    // 500ms continuous speech (RMS=0.12) in mode 0, duckAmount=0.99
    for (int b = 0; b < 50; ++b) {
        duck.BeginBlock(0, true, 0.99f, 0.018f, 1500, 1800, 0.12f, 1.0f, true, blk);
        for (uint32_t i = 0; i < blk; ++i) duck.NextSampleGain();
    }
    float gainBeforeSwitch = duck.CurrentGain();
    float maxMusicAmpAfterSwitch = 0.0f;
    // Switch to mode 1 while still speaking for 200ms
    for (int b = 0; b < 20; ++b) {
        duck.BeginBlock(1, true, 0.99f, 0.018f, 1500, 1800, 0.12f, 1.0f, true, blk);
        for (uint32_t i = 0; i < blk; ++i) {
            float g = duck.NextSampleGain();
            float amp = 0.8f * g;
            if (amp > maxMusicAmpAfterSwitch) maxMusicAmpAfterSwitch = amp;
        }
    }
    bool testA = (maxMusicAmpAfterSwitch <= 0.02f);

    // --- Self-Test B: 6ms Lookahead Dynamic-Mic Suppressor (default 55% + adjustable range + 50Hz rumble cut) ---
    MicLookaheadExpander exp(sr);
    const size_t la = exp.LookaheadFrames();
    const size_t quietSamples = (sr * 1500) / 1000;  // 1500ms quiet floor (amp=0.002) -> ~-35.6 dB floor
    const size_t consSamples = (sr * 5) / 1000;      // 5ms soft consonant onset (1kHz, amp=0.06)
    const size_t vowelSamples = (sr * 40) / 1000;    // 40ms vowel body (1kHz, amp=0.18)
    const size_t totalSamples = quietSamples + consSamples + vowelSamples;

    std::vector<float> inSig(totalSamples, 0.0f);
    std::vector<float> outSig(totalSamples, 0.0f);
    float prevGain = exp.CurrentGain();
    float maxGainStep = 0.0f;
    bool settledQuiet = false;
    float quietFloorGain = 1.0f;
    const double twoPi = 6.28318530717958647692;

    for (size_t i = 0; i < totalSamples; ++i) {
        float s = 0.0f;
        if (i < quietSamples) {
            s = (i % 2 == 0) ? 0.002f : -0.002f;
        } else if (i < quietSamples + consSamples) {
            s = 0.06f * static_cast<float>(std::sin(twoPi * 1000.0 * static_cast<double>(i - quietSamples) / static_cast<double>(sr)));
        } else {
            s = 0.18f * static_cast<float>(std::sin(twoPi * 1000.0 * static_cast<double>(i - quietSamples) / static_cast<double>(sr)));
        }
        inSig[i] = s;
        float oL = 0.0f, oR = 0.0f;
        exp.ProcessSample(s, s, true, 0.55f, oL, oR);
        outSig[i] = oL;

        float g = exp.CurrentGain();
        float step = std::fabs(g - prevGain);
        if (i > 10 && step > maxGainStep) maxGainStep = step;
        prevGain = g;

        if (i == quietSamples - 1) {
            quietFloorGain = g;
            settledQuiet = (g >= 0.010f && g <= 0.030f);
        }
    }

    // Measure first 5ms consonant energy aligned for lookahead delay
    double consInSum = 0.0, consOutSum = 0.0;
    for (size_t i = 0; i < consSamples; ++i) {
        size_t inIdx = quietSamples + i;
        size_t outIdx = inIdx + la;
        if (outIdx < totalSamples) {
            consInSum += std::fabs(inSig[inIdx]);
            consOutSum += std::fabs(outSig[outIdx]);
        }
    }
    float consPreserve = (consInSum > 0.0) ? static_cast<float>(consOutSum / consInSum) : 0.0f;

    // Adjustable dynamic-mic strength discrimination on moderate 1kHz noise (amp=0.025)
    MicLookaheadExpander expLo(sr);
    MicLookaheadExpander expHi(sr);
    for (size_t i = 0; i < quietSamples; ++i) {
        float n = 0.025f * static_cast<float>(std::sin(twoPi * 1000.0 * static_cast<double>(i) / static_cast<double>(sr)));
        float oL = 0.0f, oR = 0.0f;
        expLo.ProcessSample(n, n, true, 0.10f, oL, oR);
        expHi.ProcessSample(n, n, true, 0.90f, oL, oR);
    }
    float loGateGain = expLo.CurrentGain();
    float hiGateFloor = expHi.CurrentGain();

    // 50Hz fan/AC rumble rejection at default 55% strength (amp=0.04)
    MicLookaheadExpander expRumble(sr);
    const size_t rumbleTailStart = (sr * 1300) / 1000;
    double rumbleSumSq = 0.0;
    size_t rumbleCount = 0;
    for (size_t i = 0; i < quietSamples; ++i) {
        float rSig = 0.04f * static_cast<float>(std::sin(twoPi * 50.0 * static_cast<double>(i) / static_cast<double>(sr)));
        float oL = 0.0f, oR = 0.0f;
        expRumble.ProcessSample(rSig, rSig, true, 0.55f, oL, oR);
        if (i >= rumbleTailStart) {
            rumbleSumSq += static_cast<double>(oL * oL);
            ++rumbleCount;
        }
    }
    float rumbleOutRms = (rumbleCount > 0) ? static_cast<float>(std::sqrt(rumbleSumSq / static_cast<double>(rumbleCount))) : 1.0f;

    bool testB = settledQuiet && (consPreserve >= 0.85f) && (maxGainStep < 0.02f) &&
                 (loGateGain > 0.85f) && (hiGateFloor < 0.05f) && (rumbleOutRms < 0.008f);

    // --- Self-Test C: All 6 Mic Voice FX presets (stability, reverb/echo tail, walkie-talkie HPF) ---
    bool fxFiniteOk = true;
    float dryTailRms = 0.0f, singTailRms = 0.0f, ktvTailRms = 0.0f, hallTailRms = 0.0f;
    const size_t fxBurst = (sr * 50) / 1000;
    const size_t fxTotal = (sr * 450) / 1000;
    const size_t tailStart = (sr * 120) / 1000;
    for (int p = 0; p < 6; ++p) {
        MicVoiceFxProcessor fx(sr);
        double tailSumSq = 0.0;
        size_t tailN = 0;
        float maxPeak = 0.0f;
        for (size_t i = 0; i < fxTotal; ++i) {
            float s = (i < fxBurst) ? (0.35f * std::sin(6.283185307f * 440.0f * i / sr)) : 0.0f;
            float oL = 0.0f, oR = 0.0f;
            fx.ProcessSample(s, s, p, 0.65f, oL, oR);
            if (!std::isfinite(oL) || !std::isfinite(oR)) { fxFiniteOk = false; break; }
            maxPeak = std::max(maxPeak, std::max(std::fabs(oL), std::fabs(oR)));
            if (i >= tailStart) {
                tailSumSq += static_cast<double>(oL * oL + oR * oR) * 0.5;
                ++tailN;
            }
        }
        if (maxPeak >= 1.5f) fxFiniteOk = false;
        float rms = (tailN > 0) ? static_cast<float>(std::sqrt(tailSumSq / tailN)) : 0.0f;
        if (p == 0) dryTailRms = rms;
        else if (p == 1) singTailRms = rms;
        else if (p == 2) ktvTailRms = rms;
        else if (p == 4) hallTailRms = rms;
    }

    // Walkie-talkie (preset 5) 80Hz sub-bass attenuation relative to 1kHz
    auto measureFxToneRms = [&](int preset, double freqHz) -> float {
        MicVoiceFxProcessor fx(sr);
        double sumSq = 0.0;
        size_t n = 0;
        size_t total = (sr * 120) / 1000;
        size_t skip = (sr * 40) / 1000;
        for (size_t i = 0; i < total; ++i) {
            float s = static_cast<float>(0.25 * std::sin(6.283185307179586 * freqHz * i / sr));
            float oL = 0.0f, oR = 0.0f;
            fx.ProcessSample(s, s, preset, 1.0f, oL, oR);
            if (i >= skip) { sumSq += static_cast<double>(oL * oL); ++n; }
        }
        return (n > 0) ? static_cast<float>(std::sqrt(sumSq / n)) : 0.0f;
    };
    float wt80 = measureFxToneRms(5, 80.0);
    float wt1k = measureFxToneRms(5, 1000.0);
    float wtAttenDb = (wt80 > 1e-6f && wt1k > 1e-6f) ? static_cast<float>(20.0 * std::log10(wt1k / wt80)) : 40.0f;
    bool testC = fxFiniteOk && (dryTailRms < 0.0001f) && (singTailRms > 0.005f) && (ktvTailRms > 0.005f) && (hallTailRms > 0.005f) && (wtAttenDb > 12.0f);

    // --- Self-Test D: 100% Ducking Auto-Pause vs 99% Continuous Play ---
    VoiceDuckingProcessor duck99(sr);
    bool pausedAt99 = false;
    for (int b = 0; b < 50; ++b) {
        duck99.BeginBlock(1, true, 0.99f, 0.018f, 1500, 1800, 0.12f, 1.0f, true, blk);
        for (uint32_t i = 0; i < blk; ++i) duck99.NextSampleGain();
        if (duck99.ShouldAutoPauseDeck()) pausedAt99 = true;
    }

    VoiceDuckingProcessor duck100(sr);
    bool pausedAt100 = false;
    bool stayedPausedDuringHold = true;
    bool resumedAfterHold = false;
    float maxResumeStep = 0.0f;
    // 400ms speaking -> should fade to <= 0.004 and auto-pause
    for (int b = 0; b < 40; ++b) {
        duck100.BeginBlock(1, true, 1.00f, 0.018f, 1500, 1800, 0.12f, 1.0f, true, blk);
        for (uint32_t i = 0; i < blk; ++i) duck100.NextSampleGain();
        if (duck100.ShouldAutoPauseDeck()) pausedAt100 = true;
    }
    // 1200ms silence (still within 1500ms hold) -> must stay auto-paused
    for (int b = 0; b < 120; ++b) {
        duck100.BeginBlock(1, true, 1.00f, 0.018f, 1500, 1800, 0.001f, 1.0f, true, blk);
        for (uint32_t i = 0; i < blk; ++i) duck100.NextSampleGain();
        if (!duck100.ShouldAutoPauseDeck()) stayedPausedDuringHold = false;
    }
    // Next 600ms silence (past 1500ms hold) -> must resume smoothly from near-0
    float prevG = duck100.CurrentGain();
    for (int b = 0; b < 60; ++b) {
        duck100.BeginBlock(1, true, 1.00f, 0.018f, 1500, 1800, 0.001f, 1.0f, true, blk);
        for (uint32_t i = 0; i < blk; ++i) {
            float g = duck100.NextSampleGain();
            float step = std::fabs(g - prevG);
            if (step > maxResumeStep) maxResumeStep = step;
            prevG = g;
        }
        if (!duck100.ShouldAutoPauseDeck()) resumedAfterHold = true;
    }
    bool testD = (!pausedAt99) && pausedAt100 && stayedPausedDuringHold && resumedAfterHold && (maxResumeStep < 0.005f);

    // --- Self-Test E: Keyboard Clack Rejection (40ms confirm) + Click-Free Resume Envelope ---
    VoiceDuckingProcessor duckClack(sr);
    // 20ms loud keyboard clack (RMS=0.15) followed by 100ms silence -> must NOT trigger ducking
    for (int b = 0; b < 2; ++b) {
        duckClack.BeginBlock(1, true, 1.00f, 0.018f, 1500, 1800, 0.15f, 1.0f, true, blk);
        for (uint32_t i = 0; i < blk; ++i) duckClack.NextSampleGain();
    }
    for (int b = 0; b < 10; ++b) {
        duckClack.BeginBlock(1, true, 1.00f, 0.018f, 1500, 1800, 0.001f, 1.0f, true, blk);
        for (uint32_t i = 0; i < blk; ++i) duckClack.NextSampleGain();
    }
    bool clackDucked = duckClack.IsDuckingActive() || (duckClack.CurrentGain() < 0.99f);

    // Real 120ms speech -> MUST trigger ducking cleanly
    for (int b = 0; b < 12; ++b) {
        duckClack.BeginBlock(1, true, 1.00f, 0.018f, 1500, 1800, 0.12f, 1.0f, true, blk);
        for (uint32_t i = 0; i < blk; ++i) duckClack.NextSampleGain();
    }
    bool speechDucked = duckClack.IsDuckingActive() && (duckClack.CurrentGain() < 0.30f);

    // Click-free resume envelope check on +0.8 waveform
    DeckPauseEnvelope envCheck(sr);
    float firstSampleOut = 0.0f;
    float maxEnvStep = 0.0f;
    float prevOut = 0.0f;
    for (uint32_t i = 0; i < (sr * 30) / 1000; ++i) {
        float out = 0.8f * envCheck.NextGain(true);
        if (i == 0) firstSampleOut = out;
        float step = std::fabs(out - prevOut);
        if (step > maxEnvStep) maxEnvStep = step;
        prevOut = out;
    }
    bool testE = (!clackDucked) && speechDucked && (firstSampleOut < 0.01f) && (maxEnvStep < 0.015f);

    // --- Self-Test F: Track-Switch Pop Suppression (loud Track A -> 20ms MP3 open gap -> loud Track B -> 0ms Track C) ---
    DeckPauseEnvelope swEnv(sr);
    uint64_t swGen = 1;
    swEnv.SyncGeneration(swGen);
    float swPrev = 0.0f;
    for (uint32_t i = 0; i < (sr * 40) / 1000; ++i) {
        float l = 0.80f, r = 0.80f;
        swEnv.ProcessFrame(true, true, l, r);
        swPrev = l;
    }
    swGen = 2;
    swEnv.SyncGeneration(swGen);
    float maxSwitchPopStep = 0.0f;
    for (uint32_t i = 0; i < (sr * 20) / 1000; ++i) {
        float l = 0.0f, r = 0.0f;
        swEnv.ProcessFrame(true, false, l, r);
        float step = std::fabs(l - swPrev);
        if (step > maxSwitchPopStep) maxSwitchPopStep = step;
        swPrev = l;
    }
    for (uint32_t i = 0; i < (sr * 30) / 1000; ++i) {
        float l = -0.75f, r = -0.75f;
        swEnv.ProcessFrame(true, true, l, r);
        float step = std::fabs(l - swPrev);
        if (step > maxSwitchPopStep) maxSwitchPopStep = step;
        swPrev = l;
    }
    swGen = 3;
    swEnv.SyncGeneration(swGen);
    for (uint32_t i = 0; i < (sr * 30) / 1000; ++i) {
        float l = 0.75f, r = 0.75f;
        swEnv.ProcessFrame(true, true, l, r);
        float step = std::fabs(l - swPrev);
        if (step > maxSwitchPopStep) maxSwitchPopStep = step;
        swPrev = l;
    }
    bool testF = (maxSwitchPopStep < 0.015f);

    // --- Self-Test G: Fade-Out Completion Latch (must stay exact 0.0000 after reaching end inside same block) ---
    ChannelFadeState fs;
    fs.Sync(1, 2, 20, sr); // 20ms FadeOut
    float maxFadeTail = 0.0f;
    bool hitEnd = false;
    for (uint32_t i = 0; i < (sr * 35) / 1000; ++i) {
        float g = 1.0f;
        bool done = fs.NextFadeGain(g);
        if (hitEnd) maxFadeTail = std::max(maxFadeTail, std::fabs(g));
        if (done) hitEnd = true;
    }
    bool testG = hitEnd && (maxFadeTail <= 0.00001f);

    // --- Self-Test H: Zero Mic Gain must NEVER trigger ducking or auto-pause ---
    VoiceDuckingProcessor duckZeroMic(sr);
    for (int b = 0; b < 50; ++b) {
        duckZeroMic.BeginBlock(1, true, 1.00f, 0.018f, 1500, 1800, 0.25f, 0.0f, true, blk);
        for (uint32_t i = 0; i < blk; ++i) duckZeroMic.NextSampleGain();
    }
    bool testH = (!duckZeroMic.IsDuckingActive()) && (!duckZeroMic.ShouldAutoPauseDeck()) && (duckZeroMic.CurrentGain() > 0.99f);

    if (reportBuf && reportBufChars > 0) {
        _snwprintf_s(reportBuf, reportBufChars, _TRUNCATE,
            L"DuckSwitch: preGain=%.4f maxAmp=%.4f ok=%d | Expander: quietFloor=%.3f consPreserve=%.1f%% maxStep=%.4f lo=%.2f hi=%.3f humRms=%.5f ok=%d | MicFx: dry=%.4f sing=%.3f ktv=%.3f hall=%.3f wtCut=%.1fdB ok=%d | AutoPause: p99=%d p100=%d hold=%d res=%d ok=%d | Clack: clackDuck=%d speechDuck=%d popMax=%.4f ok=%d | SwitchPop: maxStep=%.4f ok=%d | FadeTail: maxTail=%.5f ok=%d | ZeroMicDuck: ok=%d",
            gainBeforeSwitch, maxMusicAmpAfterSwitch, testA ? 1 : 0,
            quietFloorGain, consPreserve * 100.0f, maxGainStep, loGateGain, hiGateFloor, rumbleOutRms, testB ? 1 : 0,
            dryTailRms, singTailRms, ktvTailRms, hallTailRms, wtAttenDb, testC ? 1 : 0,
            pausedAt99 ? 1 : 0, pausedAt100 ? 1 : 0, stayedPausedDuringHold ? 1 : 0, resumedAfterHold ? 1 : 0, testD ? 1 : 0,
            clackDucked ? 1 : 0, speechDucked ? 1 : 0, maxEnvStep, testE ? 1 : 0,
            maxSwitchPopStep, testF ? 1 : 0,
            maxFadeTail, testG ? 1 : 0,
            testH ? 1 : 0);
    }
    return (testA && testB && testC && testD && testE && testF && testG && testH) ? 1 : 0;
}

} // extern "C"
