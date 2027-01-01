#pragma once

#include <stdint.h>

#ifdef MMM_EXPORTS
#define MMM_API __declspec(dllexport)
#else
#define MMM_API __declspec(dllimport)
#endif

extern "C" {

struct MMM_DeviceInfo {
    wchar_t id[256];
    wchar_t name[256];
    int isDefault;
    int isVirtualCable;
};

struct MMM_ProcessInfo {
    uint32_t pid;
    wchar_t processName[128];
    wchar_t displayTitle[256];
    int isPlayingAudio;
};

struct MMM_StartConfig {
    wchar_t micDeviceId[256];      // Empty = default capture device
    wchar_t outputDeviceId[256];   // Required playback device (e.g. CABLE Input)
    int musicSourceMode;           // 0 = ProcessInclude, 1 = ProcessExclude, 2 = DeviceLoopback, 3 = None
    uint32_t targetPid;            // For modes 0 and 1
    wchar_t loopbackDeviceId[256]; // For mode 2; empty = default render device
    wchar_t monitorDeviceId[256];  // Optional local headphones for monitoring soundboard deck
};

struct MMM_RuntimeStatus {
    int isRunning;
    int sampleRate;
    int channels;
    int processLoopbackSupported;
    int isDuckingActive;
    float micLevel;
    float musicLevel;
    float outputLevel;
    uint32_t micPackets;
    uint32_t musicPackets;
    uint32_t renderCallbacks;
    int lastMusicErrorHr;
    // Soundboard deck status
    int deckIsPlaying;
    int deckIsPaused;
    int deckActiveSlot;
    int deckPositionMs;
    int deckDurationMs;
    float deckLevel;
    float currentDuckGain;
    int deckDuckAutoPaused;
    // Headphone-only PFL (Pre-Fader Listen) status — never leaks to audience
    int pflIsPlaying;
    int pflActiveSlot;
    int pflPositionMs;
    // Fade-out & broadcast archive recording status
    int deckIsFadingOut;
    int recIsRecording;
    int recElapsedMs;
};

MMM_API int __cdecl MMM_ProbeProcessLoopback(int* outHResult);
MMM_API int __cdecl MMM_EnumDevices(int dataFlow, MMM_DeviceInfo* buffer, int maxCount);
MMM_API int __cdecl MMM_EnumAudioProcesses(MMM_ProcessInfo* buffer, int maxCount);
MMM_API int __cdecl MMM_Start(const MMM_StartConfig* cfg, wchar_t* errBuf, int errBufChars);
MMM_API int __cdecl MMM_UpdateMusicSource(int musicSourceMode, uint32_t targetPid, const wchar_t* loopbackDeviceId, wchar_t* errBuf, int errBufChars);
MMM_API void __cdecl MMM_Stop();
MMM_API void __cdecl MMM_SetMixParams(int mixMode, float micGain, float musicGain, int duckingEnabled, float duckingAmount, float duckingThreshold);
MMM_API void __cdecl MMM_SetDuckingTiming(int holdMs, int releaseMs);
MMM_API int __cdecl MMM_SetProcessTreeVolume(uint32_t rootPid, float volumeScalar);
MMM_API void __cdecl MMM_RestoreProcessTreeVolumes();
MMM_API void __cdecl MMM_SetExternalCompGain(float compGain);
MMM_API void __cdecl MMM_SetDspOptions(int noiseGateEnabled, int musicBoostEnabled);
MMM_API void __cdecl MMM_SetNoiseGateStrength(float strength);
MMM_API void __cdecl MMM_SetLimiterParams(int enabled, float thresholdDb);
MMM_API void __cdecl MMM_SetEqParams(int enabled, const float* bandGainsDb20, float preampDb, float stereoWidth);
MMM_API void __cdecl MMM_SetMicFx(int preset, float intensity);
MMM_API void __cdecl MMM_SetMicMute(int muted);
MMM_API int __cdecl MMM_GetMicMute();
MMM_API void __cdecl MMM_SetMasterGain(float masterGain);
MMM_API void __cdecl MMM_SetMasterMute(int muted);
MMM_API int __cdecl MMM_GetMasterMute();
MMM_API void __cdecl MMM_SetLoopbackToAir(int onAir);
MMM_API int __cdecl MMM_GetLoopbackToAir();
MMM_API void __cdecl MMM_SetMonitorParams(float monitorGain, int monitorMicEnabled);
MMM_API void __cdecl MMM_SetMonitorFollowDuck(int followDuck);
MMM_API int __cdecl MMM_UpdateMonitorDevice(const wchar_t* monitorDeviceId);
MMM_API int __cdecl MMM_EnsureDeviceMaxVolume(const wchar_t* deviceId);
MMM_API void __cdecl MMM_GetStatus(MMM_RuntimeStatus* outStatus);
MMM_API int __cdecl MMM_GetDefaultDeviceId(int dataFlow, wchar_t* outId, int outIdChars);
MMM_API int __cdecl MMM_SetDefaultDevice(const wchar_t* deviceId);
MMM_API int __cdecl MMM_SetEndpointVisibility(const wchar_t* deviceId, int visible);

// Built-in Media Foundation Soundboard Deck API
MMM_API int __cdecl MMM_DeckPlayFile(int slotIndex, const wchar_t* filePath, int startPositionMs, int loop, wchar_t* errBuf, int errBufChars);
MMM_API int __cdecl MMM_DeckPlayFileEx(int slotIndex, const wchar_t* filePath, int startPositionMs, int loop, float trackGain, int crossfadeMs, wchar_t* errBuf, int errBufChars);
MMM_API int __cdecl MMM_DeckPlayFileTrim(int slotIndex, const wchar_t* filePath, int startPositionMs, int endPositionMs, int loop, float trackGain, int crossfadeMs, wchar_t* errBuf, int errBufChars);
MMM_API void __cdecl MMM_DeckSetTrimRange(int startPositionMs, int endPositionMs);
MMM_API void __cdecl MMM_DeckSetTrackGain(float trackGain);
MMM_API int __cdecl MMM_DeckFadeOutStop(int fadeMs);
MMM_API int __cdecl MMM_DeckSeek(int positionMs);
MMM_API void __cdecl MMM_DeckSetPaused(int paused);
MMM_API void __cdecl MMM_DeckStop();
MMM_API void __cdecl MMM_DeckRemapAfterSlotRemoved(int removedSlotIndex);
MMM_API void __cdecl MMM_DeckRemapAfterSlotMoved(int fromSlotIndex, int toSlotIndex);
MMM_API void __cdecl MMM_DeckSetLoop(int loop);
MMM_API int __cdecl MMM_AnalyzeTrackLoudness(const wchar_t* filePath, float* outLufs, float* outGainLinear, float* outPeak);
MMM_API int __cdecl MMM_RecStart(const wchar_t* filePath, int bitrateBps, wchar_t* errBuf, int errBufChars);
MMM_API void __cdecl MMM_RecStop();
MMM_API int __cdecl MMM_PflPlayFile(int slotIndex, const wchar_t* filePath, int startPositionMs, const wchar_t* monitorDeviceId, float gain, wchar_t* errBuf, int errBufChars);
MMM_API int __cdecl MMM_PflSeek(int positionMs);
MMM_API void __cdecl MMM_PflStop();
MMM_API void __cdecl MMM_PflSetGain(float gain);
MMM_API void __cdecl MMM_PflRemapAfterSlotRemoved(int removedSlotIndex);
MMM_API void __cdecl MMM_PflRemapAfterSlotMoved(int fromSlotIndex, int toSlotIndex);
MMM_API int __cdecl MMM_ProbeAudioDurationMs(const wchar_t* filePath);
MMM_API int __cdecl MMM_ExtractWaveformPeaks(const wchar_t* filePath, float* outPeaks, int peakCount, int* outDurationMs);
MMM_API int __cdecl MMM_SfxPlayFile(int tagId, const wchar_t* filePath, float gain, wchar_t* errBuf, int errBufChars);
MMM_API int __cdecl MMM_SfxGetActiveTag();
MMM_API void __cdecl MMM_SfxStopAll();
MMM_API int __cdecl MMM_RunDspSelfTest(wchar_t* reportBuf, int reportBufChars);

} // extern "C"
