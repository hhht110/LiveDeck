#ifndef UNICODE
#define UNICODE
#endif
#ifndef _UNICODE
#define _UNICODE
#endif

#include <windows.h>
#include <cmath>
#include <cstdint>
#include <cstdio>
#include <limits>
#include <vector>
#include "AudioEngine.h"

static bool WriteTestWav(const wchar_t* path, uint32_t sampleRate, uint32_t seconds, double freqHz) {
    FILE* f = nullptr;
    if (_wfopen_s(&f, path, L"wb") != 0 || !f) return false;
    uint32_t channels = 2;
    uint32_t bits = 16;
    uint32_t frames = sampleRate * seconds;
    uint32_t dataSize = frames * channels * (bits / 8);
    uint32_t riffSize = 36 + dataSize;
    uint32_t byteRate = sampleRate * channels * (bits / 8);
    uint16_t blockAlign = static_cast<uint16_t>(channels * (bits / 8));
    uint16_t fmtTag = 1;
    uint32_t fmtSize = 16;

    fwrite("RIFF", 1, 4, f); fwrite(&riffSize, 4, 1, f);
    fwrite("WAVEfmt ", 1, 8, f); fwrite(&fmtSize, 4, 1, f);
    fwrite(&fmtTag, 2, 1, f); fwrite(&channels, 2, 1, f);
    fwrite(&sampleRate, 4, 1, f); fwrite(&byteRate, 4, 1, f);
    fwrite(&blockAlign, 2, 1, f); fwrite(&bits, 2, 1, f);
    fwrite("data", 1, 4, f); fwrite(&dataSize, 4, 1, f);

    std::vector<int16_t> samples(frames * channels);
    const double twoPi = 6.283185307179586;
    for (uint32_t i = 0; i < frames; ++i) {
        int16_t s = static_cast<int16_t>(std::sin(twoPi * freqHz * i / sampleRate) * 14000.0);
        samples[i * 2] = s;
        samples[i * 2 + 1] = s;
    }
    fwrite(samples.data(), sizeof(int16_t), samples.size(), f);
    fclose(f);
    return true;
}

int wmain() {
    const wchar_t* wav1 = L"d:\\codex-worktrees\\streamer-soundboard\\build-obj\\test_tone1.wav";
    const wchar_t* wav2 = L"d:\\codex-worktrees\\streamer-soundboard\\build-obj\\test_tone2.wav";
    WriteTestWav(wav1, 48000, 2, 440.0);
    WriteTestWav(wav2, 48000, 2, 660.0);

    MMM_DeviceInfo renderDevs[32]{};
    int rCount = MMM_EnumDevices(0, renderDevs, 32);
    MMM_DeviceInfo capDevs[32]{};
    int cCount = MMM_EnumDevices(1, capDevs, 32);
    if (rCount == 0 || cCount == 0) {
        wprintf(L"No audio devices found.\n");
        return 1;
    }

    MMM_StartConfig cfg{};
    for (int i = 0; i < cCount; ++i) {
        if (!capDevs[i].isVirtualCable || i == 0) {
            wcscpy_s(cfg.micDeviceId, capDevs[i].id);
            if (!capDevs[i].isVirtualCable) break;
        }
    }
    for (int i = 0; i < rCount; ++i) {
        if (renderDevs[i].isVirtualCable && wcsstr(renderDevs[i].name, L"16ch") == nullptr) {
            wcscpy_s(cfg.outputDeviceId, renderDevs[i].id);
            break;
        }
    }
    if (!cfg.outputDeviceId[0]) wcscpy_s(cfg.outputDeviceId, renderDevs[0].id);
    cfg.musicSourceMode = 3; // Deck only for test

    // Mute gain during automated self-test so nothing blasts out of speakers/mic
    MMM_SetMixParams(2, 0.0f, 0.0f, 0, 0.5f, 0.03f);
    MMM_SetDspOptions(0, 0);
    MMM_SetMonitorParams(0.0f, 0);

    wchar_t err[512]{};
    if (!MMM_Start(&cfg, err, 512)) {
        wprintf(L"MMM_Start FAILED: %ls\n", err);
        return 1;
    }

    int probedDur = MMM_ProbeAudioDurationMs(wav1);
    wprintf(L"=== Test 0: Probe Duration ===\nprobedDurMs=%d\n", probedDur);

    float peaks[100]{};
    int wfDur = 0;
    int wfCount = MMM_ExtractWaveformPeaks(wav1, peaks, 100, &wfDur);
    float peakSum = 0.0f;
    for (int i = 0; i < 100; ++i) peakSum += peaks[i];
    float peakAvg = peakSum / 100.0f;
    wprintf(L"\n=== Test 0b: Extract Waveform Peaks ===\ncount=%d wfDurMs=%d avgPeak=%.3f\n", wfCount, wfDur, peakAvg);

    wprintf(L"\n=== Test 1: Play Slot 0 starting at 600ms (440Hz, 2s) ===\n");
    if (!MMM_DeckPlayFile(0, wav1, 600, 0, err, 512)) {
        wprintf(L"MMM_DeckPlayFile(0) FAILED: %ls\n", err);
        MMM_Stop();
        return 1;
    }
    Sleep(350);
    MMM_RuntimeStatus st1{};
    MMM_GetStatus(&st1);
    wprintf(L"Slot0: playing=%d activeSlot=%d posMs=%d durMs=%d deckLvl=%.3f renderCb=%u\n",
        st1.deckIsPlaying, st1.deckActiveSlot, st1.deckPositionMs, st1.deckDurationMs, st1.deckLevel, st1.renderCallbacks);

    wprintf(L"\n=== Test 1b: 20-Band EQ + Stereo Expander (15.60.3.9.2.2) ===\n");
    const float eq20[20] = {
        0.7f, 2.6f, 1.9f, 1.6f, -1.2f, -0.5f, -1.2f, 0.3f, -1.2f, 0.1f,
        -1.9f, -0.3f, 0.8f, 1.0f, 0.3f, 3.7f, 5.4f, 5.3f, 4.4f, 8.2f
    };
    MMM_SetEqParams(1, eq20, -2.0f, 1.35f);
    Sleep(150);
    MMM_RuntimeStatus stEq{};
    MMM_GetStatus(&stEq);
    MMM_SetEqParams(0, eq20, 0.0f, 1.0f);
    wprintf(L"EQ: deckLvl=%.3f finite=%d\n", stEq.deckLevel, (std::isfinite(stEq.deckLevel) && stEq.deckLevel > 0.05f) ? 1 : 0);

    wprintf(L"\n=== Test 2: Live Seek while Playing to 1200ms ===\n");
    int seekLiveOk = MMM_DeckSeek(1200);
    Sleep(180);
    MMM_RuntimeStatus stSeekLive{};
    MMM_GetStatus(&stSeekLive);
    wprintf(L"SeekLive: ok=%d posMs=%d\n", seekLiveOk, stSeekLive.deckPositionMs);

    wprintf(L"\n=== Test 3: Pause & Seek while Paused to 400ms ===\n");
    MMM_DeckSetPaused(1);
    Sleep(80);
    int seekPausedOk = MMM_DeckSeek(400);
    Sleep(150);
    MMM_RuntimeStatus stP1{};
    MMM_GetStatus(&stP1);
    Sleep(300);
    MMM_RuntimeStatus stP2{};
    MMM_GetStatus(&stP2);
    wprintf(L"PausedSeek: ok=%d isPaused=%d pos1=%d pos2=%d\n", seekPausedOk, stP2.deckIsPaused, stP1.deckPositionMs, stP2.deckPositionMs);

    wprintf(L"\n=== Test 4: Resume Slot 0 & Verify Progress Continues ===\n");
    MMM_DeckSetPaused(0);
    Sleep(300);
    MMM_RuntimeStatus stR{};
    MMM_GetStatus(&stR);
    wprintf(L"Resumed: isPaused=%d pos=%d\n", stR.deckIsPaused, stR.deckPositionMs);

    wprintf(L"\n=== Test 5: 100%% Ducking Param & Timing + Instant Switch to Slot 1 ===\n");
    MMM_SetMixParams(1, 0.0f, 0.0f, 1, 1.0f, 0.018f);
    MMM_SetDuckingTiming(1500, 2500);
    MMM_SetMonitorFollowDuck(1);
    MMM_SetExternalCompGain(1.0f);
    MMM_RestoreProcessTreeVolumes();
    if (!MMM_DeckPlayFile(1, wav2, 0, 0, err, 512)) {
        wprintf(L"MMM_DeckPlayFile(1) FAILED: %ls\n", err);
        MMM_Stop();
        return 1;
    }
    Sleep(180);
    MMM_RuntimeStatus st2{};
    MMM_GetStatus(&st2);
    wprintf(L"Slot1: playing=%d activeSlot=%d posMs=%d durMs=%d deckLvl=%.3f\n",
        st2.deckIsPlaying, st2.deckActiveSlot, st2.deckPositionMs, st2.deckDurationMs, st2.deckLevel);

    wprintf(L"\n=== Test 6: Hot-Swap Monitor Device to Off ===\n");
    int monOk = MMM_UpdateMonitorDevice(L"");
    wprintf(L"MMM_UpdateMonitorDevice ok=%d\n", monOk);

    wprintf(L"\n=== Test 6b: PFL Local Headphone Preview & Seek (Zero Audience Leak) ===\n");
    MMM_DeckStop();
    Sleep(40);
    int pflStartOk = MMM_PflPlayFile(0, wav1, 300, L"", 0.45f, err, 512);
    Sleep(220);
    MMM_RuntimeStatus stPflOn{};
    MMM_GetStatus(&stPflOn);
    int pflSeekOk = MMM_PflSeek(1100);
    Sleep(180);
    MMM_RuntimeStatus stPflSeek{};
    MMM_GetStatus(&stPflSeek);
    MMM_PflStop();
    Sleep(80);
    MMM_RuntimeStatus stPflOff{};
    MMM_GetStatus(&stPflOff);
    bool pflTestOk = (pflStartOk == 1) && (stPflOn.pflIsPlaying == 1) && (stPflOn.pflActiveSlot == 0) &&
                     (stPflOn.deckIsPlaying == 0) &&
                     (pflSeekOk == 1) && (stPflSeek.pflIsPlaying == 1) && (stPflSeek.pflPositionMs >= 1050) && (stPflSeek.deckIsPlaying == 0) &&
                     (stPflOff.pflIsPlaying == 0);
    wprintf(L"PFL: start=%d on=%d slot=%d deckOn=%d posMs=%d seekOk=%d seekPos=%d off=%d ok=%d\n",
        pflStartOk, stPflOn.pflIsPlaying, stPflOn.pflActiveSlot, stPflOn.deckIsPlaying, stPflOn.pflPositionMs,
        pflSeekOk, stPflSeek.pflPositionMs, stPflOff.pflIsPlaying, pflTestOk ? 1 : 0);

    wprintf(L"\n=== Test 6c: Cough-Mute Key (MMM_SetMicMute) ===\n");
    MMM_SetMicMute(1);
    int muteStateOn = MMM_GetMicMute();
    Sleep(60);
    MMM_RuntimeStatus stMuteOn{};
    MMM_GetStatus(&stMuteOn);
    MMM_SetMicMute(0);
    int muteStateOff = MMM_GetMicMute();
    Sleep(40);
    bool micMuteOk = (muteStateOn == 1) && (stMuteOn.micLevel <= 0.001f) && (muteStateOff == 0);
    wprintf(L"CoughMute: on=%d off=%d lvl=%.4f ok=%d\n",
        muteStateOn, muteStateOff, stMuteOn.micLevel, micMuteOk ? 1 : 0);

    wprintf(L"\n=== Test 6d: LUFS Loudness + Limiter + Dual-Stream Crossfade + FadeOut ===\n");
    float lufs1 = 0.0f, gain1 = 1.0f, peak1 = 0.0f;
    int lufsOk = MMM_AnalyzeTrackLoudness(wav1, &lufs1, &gain1, &peak1);
    MMM_SetLimiterParams(1, -3.0f);
    int xfStart1 = MMM_DeckPlayFileEx(0, wav1, 0, 0, gain1, 0, err, 512);
    Sleep(150);
    int xfStart2 = MMM_DeckPlayFileEx(1, wav2, 0, 0, 1.0f, 350, err, 512);
    Sleep(200);
    MMM_RuntimeStatus stXf{};
    MMM_GetStatus(&stXf);
    int foOk = MMM_DeckFadeOutStop(260);
    Sleep(100);
    MMM_RuntimeStatus stFoMid{};
    MMM_GetStatus(&stFoMid);
    Sleep(350);
    MMM_RuntimeStatus stFoEnd{};
    MMM_GetStatus(&stFoEnd);
    bool bcastOk = (lufsOk == 1) && (lufs1 > -30.0f && lufs1 < 0.0f) && (gain1 > 0.2f && gain1 < 4.0f) &&
                   (xfStart1 == 1) && (xfStart2 == 1) && (stXf.deckIsPlaying == 1) && (stXf.deckActiveSlot == 1) &&
                   (foOk == 1) && (stFoMid.deckIsFadingOut == 1) && (stFoEnd.deckIsPlaying == 0);
    wprintf(L"Broadcast: lufs=%.2f gain=%.3f xfSlot=%d foMid=%d foEndPlay=%d ok=%d\n",
        lufs1, gain1, stXf.deckActiveSlot, stFoMid.deckIsFadingOut, stFoEnd.deckIsPlaying, bcastOk ? 1 : 0);

    wprintf(L"\n=== Test 6e: Media Foundation AAC (.m4a) Archive Recording ===\n");
    const wchar_t* recPath = L"d:\\codex-worktrees\\streamer-soundboard\\build-obj\\test_archive.m4a";
    DeleteFileW(recPath);
    int recStartOk = MMM_RecStart(recPath, 96000, err, 512);
    MMM_DeckPlayFileEx(0, wav1, 0, 1, 1.0f, 0, err, 512);
    Sleep(850);
    MMM_RuntimeStatus stRec{};
    MMM_GetStatus(&stRec);
    MMM_RecStop();
    MMM_DeckStop();
    WIN32_FILE_ATTRIBUTE_DATA fad{};
    DWORD recBytes = GetFileAttributesExW(recPath, GetFileExInfoStandard, &fad) ? fad.nFileSizeLow : 0;
    int recDurMs = MMM_ProbeAudioDurationMs(recPath);
    bool recTestOk = (recStartOk == 1) && (stRec.recIsRecording == 1) && (recBytes > 2000) && (recBytes < 120000) && (recDurMs >= 400);
    wprintf(L"RecM4a: start=%d active=%d elapsed=%d bytes=%lu durMs=%d ok=%d\n",
        recStartOk, stRec.recIsRecording, stRec.recElapsedMs, recBytes, recDurMs, recTestOk ? 1 : 0);
    if (!recStartOk) wprintf(L"RecErr: %ls\n", err);

    wprintf(L"\n=== Test 6f: Lossless Trim Start/End Range & Loop ===\n");
    int trimOk1 = MMM_DeckPlayFileTrim(0, wav1, 200, 700, 0, 1.0f, 0, err, 512);
    Sleep(800);
    MMM_RuntimeStatus stTrimEnd{};
    MMM_GetStatus(&stTrimEnd);
    int trimOkLoop = MMM_DeckPlayFileTrim(0, wav1, 200, 700, 1, 1.0f, 0, err, 512);
    Sleep(850);
    MMM_RuntimeStatus stTrimLoop{};
    MMM_GetStatus(&stTrimLoop);
    MMM_DeckSetTrimRange(100, 1500);
    Sleep(50);
    MMM_DeckStop();
    bool trimTestOk = (trimOk1 == 1) && (stTrimEnd.deckIsPlaying == 0) &&
                      (trimOkLoop == 1) && (stTrimLoop.deckIsPlaying == 1) && (stTrimLoop.deckPositionMs >= 150 && stTrimLoop.deckPositionMs <= 750);
    wprintf(L"Trim: start=%d endPlay=%d loopStart=%d loopPlay=%d loopPos=%d ok=%d\n",
        trimOk1, stTrimEnd.deckIsPlaying, trimOkLoop, stTrimLoop.deckIsPlaying, stTrimLoop.deckPositionMs, trimTestOk ? 1 : 0);

    wprintf(L"\n=== Test 6g: Master Output Fader (MMM_SetMasterGain) ===\n");
    MMM_DeckPlayFileEx(0, wav1, 0, 1, 1.0f, 0, err, 512);
    MMM_SetMixParams(2, 1.0f, 1.0f, 0, 0.0f, 0.02f);
    MMM_SetMasterGain(0.0f);
    Sleep(350);
    MMM_RuntimeStatus stMg0{};
    MMM_GetStatus(&stMg0);
    MMM_SetMasterGain(1.0f);
    Sleep(250);
    MMM_RuntimeStatus stMg1{};
    MMM_GetStatus(&stMg1);
    MMM_SetMasterGain(1.5f);
    Sleep(200);
    MMM_RuntimeStatus stMg15{};
    MMM_GetStatus(&stMg15);
    MMM_SetMasterGain(1.0f);
    bool masterGainOk = (stMg0.outputLevel < 0.01f) && (stMg1.outputLevel > 0.1f) && (stMg15.outputLevel <= 1.0f && stMg15.outputLevel > 0.1f);
    wprintf(L"MasterGain: g0=%.4f g1=%.4f g15=%.4f ok=%d\n",
        stMg0.outputLevel, stMg1.outputLevel, stMg15.outputLevel, masterGainOk ? 1 : 0);

    wprintf(L"\n=== Test 6h: Emergency Master Mute (MMM_SetMasterMute) ===\n");
    MMM_SetMasterMute(1);
    int mmOn = MMM_GetMasterMute();
    Sleep(580); // Allow 120ms VU peak-ballistics decay to settle below 0.01 after 10ms audio ramp-to-zero
    MMM_RuntimeStatus stMmOn{};
    MMM_GetStatus(&stMmOn);
    MMM_SetMasterMute(0);
    int mmOff = MMM_GetMasterMute();
    Sleep(250);
    MMM_RuntimeStatus stMmOff{};
    MMM_GetStatus(&stMmOff);
    MMM_DeckStop();
    bool masterMuteOk = (mmOn == 1) && (stMmOn.isRunning == 1) && (stMmOn.outputLevel < 0.01f) &&
                        (stMmOn.micLevel < 0.01f) && (stMmOn.musicLevel < 0.01f) &&
                        (mmOff == 0) && (stMmOff.isRunning == 1) && (stMmOff.outputLevel > 0.1f);
    wprintf(L"MasterMute: on=%d runOn=%d outOn=%.4f micOn=%.4f musOn=%.4f off=%d outOff=%.4f ok=%d\n",
        mmOn, stMmOn.isRunning, stMmOn.outputLevel, stMmOn.micLevel, stMmOn.musicLevel, mmOff, stMmOff.outputLevel, masterMuteOk ? 1 : 0);

    wprintf(L"\n=== Test 6i: Single-Voice Toggle SFX Overlay Bus ===\n");
    MMM_DeckPlayFileEx(0, wav1, 0, 1, 1.0f, 0, err, 512);
    int sfxPlayRes = MMM_SfxPlayFile(10, wav2, 0.7f, err, 512);
    int sfxTagOn = MMM_SfxGetActiveTag();
    Sleep(180);
    MMM_RuntimeStatus stSfx{};
    MMM_GetStatus(&stSfx);
    int sfxToggleOffRes = MMM_SfxPlayFile(10, wav2, 0.7f, err, 512);
    int sfxTagOff = MMM_SfxGetActiveTag();
    MMM_SfxStopAll();
    bool sfxTestOk = (sfxPlayRes == 1) && (sfxTagOn == 10) && (stSfx.deckIsPlaying == 1) && (stSfx.outputLevel > 0.1f) &&
                     (sfxToggleOffRes == 2) && (sfxTagOff == -1);
    wprintf(L"SFX: play=%d tagOn=%d toggleOff=%d tagOff=%d deckOn=%d out=%.3f ok=%d\n",
        sfxPlayRes, sfxTagOn, sfxToggleOffRes, sfxTagOff, stSfx.deckIsPlaying, stSfx.outputLevel, sfxTestOk ? 1 : 0);
    MMM_DeckStop();

    wprintf(L"\n=== Test 6j: Sequential Fade-Out -> Breath -> Fade-In (Zero Overlap) ===\n");
    int seqStart1 = MMM_DeckPlayFileTrim(0, wav1, 0, 0, 0, 1.0f, 0, err, 512);
    Sleep(180);
    int seqFoOk = MMM_DeckFadeOutStop(260);
    Sleep(580); // Wait for 260ms fade-out + VU peak-ballistics decay to settle below 0.02
    MMM_RuntimeStatus stSeqMid{};
    MMM_GetStatus(&stSeqMid);
    Sleep(120); // Natural radio breath gap
    int seqStart2 = MMM_DeckPlayFileTrim(1, wav2, 0, 0, 0, 1.0f, -260, err, 512);
    Sleep(220);
    MMM_RuntimeStatus stSeqIn{};
    MMM_GetStatus(&stSeqIn);
    bool seqFadeOk = (seqStart1 == 1) && (seqFoOk == 1) &&
                     (stSeqMid.deckIsPlaying == 0) && (stSeqMid.outputLevel < 0.02f) &&
                     (seqStart2 == 1) && (stSeqIn.deckIsPlaying == 1) && (stSeqIn.deckActiveSlot == 1) &&
                     (stSeqIn.deckLevel > 0.05f);
    wprintf(L"SeqFade: foEndPlay=%d foEndOut=%.4f inPlay=%d inSlot=%d inLvl=%.3f ok=%d\n",
        stSeqMid.deckIsPlaying, stSeqMid.outputLevel, stSeqIn.deckIsPlaying, stSeqIn.deckActiveSlot, stSeqIn.deckLevel, seqFadeOk ? 1 : 0);
    MMM_DeckStop();

    wprintf(L"\n=== Test 6k: Deck Real-Time Pacing (No Frame Drop / No Fast-Forward) ===\n");
    int paceStart = MMM_DeckPlayFileTrim(0, wav1, 0, 0, 0, 1.0f, 0, err, 512);
    Sleep(600);
    MMM_RuntimeStatus stPace{};
    MMM_GetStatus(&stPace);
    bool paceOk = (paceStart == 1) && (stPace.deckIsPlaying == 1) &&
                  (stPace.deckPositionMs >= 400 && stPace.deckPositionMs <= 950) &&
                  (stPace.deckLevel > 0.05f);
    wprintf(L"Pacing: play=%d posMs=%d lvl=%.3f ok=%d\n",
        stPace.deckIsPlaying, stPace.deckPositionMs, stPace.deckLevel, paceOk ? 1 : 0);
    MMM_DeckStop();

    wprintf(L"\n=== Test 6l: Live Slot Move Remap (09 -> 02 while playing) ===\n");
    int mvStart = MMM_DeckPlayFileTrim(8, wav1, 0, 0, 0, 1.0f, 0, err, 512);
    Sleep(180);
    MMM_DeckRemapAfterSlotMoved(8, 1); // 09 (idx 8) -> 02 (idx 1)
    MMM_RuntimeStatus stMv1{};
    MMM_GetStatus(&stMv1);
    MMM_DeckRemapAfterSlotMoved(0, 5); // 01 (idx 0) -> 06 (idx 5): idx 1 shifts to 0
    MMM_RuntimeStatus stMv2{};
    MMM_GetStatus(&stMv2);
    MMM_DeckRemapAfterSlotMoved(4, 0); // 05 (idx 4) -> 01 (idx 0): idx 0 shifts to 1
    MMM_RuntimeStatus stMv3{};
    MMM_GetStatus(&stMv3);
    bool moveRemapOk = (mvStart == 1) &&
                       (stMv1.deckIsPlaying == 1) && (stMv1.deckActiveSlot == 1) && (stMv1.deckLevel > 0.05f) &&
                       (stMv2.deckIsPlaying == 1) && (stMv2.deckActiveSlot == 0) &&
                       (stMv3.deckIsPlaying == 1) && (stMv3.deckActiveSlot == 1);
    wprintf(L"MoveRemap: mv1=%d mv2=%d mv3=%d play=%d lvl=%.3f ok=%d\n",
        stMv1.deckActiveSlot, stMv2.deckActiveSlot, stMv3.deckActiveSlot,
        stMv3.deckIsPlaying, stMv3.deckLevel, moveRemapOk ? 1 : 0);
    MMM_DeckStop();

    wprintf(L"\n=== Test 6m: FFI Bounds & NaN Safety ===\n");
    float guardPeaks[16];
    for (int i = 0; i < 16; ++i) guardPeaks[i] = -123.0f;
    int badCountRet = MMM_ExtractWaveformPeaks(wav1, guardPeaks, 5, nullptr);
    bool guardIntact = (badCountRet == 0);
    for (int i = 0; i < 16; ++i) {
        if (guardPeaks[i] != -123.0f) guardIntact = false;
    }
    float nanVal = std::numeric_limits<float>::quiet_NaN();
    MMM_SetMixParams(1, nanVal, nanVal, 1, nanVal, nanVal);
    MMM_SetMixParams(1, 1.0f, 1.0f, 1, 0.55f, 0.025f);
    wprintf(L"FfiSafety: badCountRet=%d guardIntact=%d\n", badCountRet, guardIntact ? 1 : 0);

    wprintf(L"\n=== Test 6n: External Loopback PFL Gate (Zero Impact on Built-in Deck) ===\n");
    int lpInit = MMM_GetLoopbackToAir();
    MMM_SetLoopbackToAir(0);
    int lpOff = MMM_GetLoopbackToAir();
    bool lpDeckStarted = MMM_DeckPlayFile(0, wav1, 0, 0, err, 512) != 0;
    Sleep(260);
    MMM_RuntimeStatus stLp{};
    MMM_GetStatus(&stLp);
    MMM_DeckStop();
    // Peak meter decay tau is 120ms: 0.320 * exp(-900/120) ≈ 0.00018 < 0.001
    Sleep(900);
    MMM_RuntimeStatus stIdle{};
    MMM_GetStatus(&stIdle);
    MMM_SetLoopbackToAir(1);
    int lpOn = MMM_GetLoopbackToAir();
    bool lpOk = (lpInit == 1) && (lpOff == 0) && (lpOn == 1) && lpDeckStarted &&
                (stLp.deckIsPlaying == 1) && (stLp.deckLevel > 0.25f) &&
                (stIdle.deckIsPlaying == 0) && (stIdle.musicLevel < 0.001f);
    wprintf(L"LoopbackPfl: init=%d off=%d on=%d deckPlay=%d deckLvl=%.3f idleDeck=%d idleMusicLvl=%.5f ok=%d\n",
        lpInit, lpOff, lpOn, stLp.deckIsPlaying, stLp.deckLevel, stIdle.deckIsPlaying, stIdle.musicLevel, lpOk ? 1 : 0);
    if (!lpOk) {
        MMM_Stop();
        return 1;
    }

    wprintf(L"\n=== Test 7: Rapid 30x Alternating Switch Stress Test ===\n");
    DWORD tSw0 = GetTickCount();
    bool rapidApiOk = true;
    for (int i = 0; i < 30; ++i) {
        int slot = i % 2;
        if (!MMM_DeckPlayFile(slot, slot == 0 ? wav1 : wav2, 0, 0, err, 512)) {
            rapidApiOk = false;
            break;
        }
    }
    DWORD dtSwitch = GetTickCount() - tSw0;
    Sleep(200);
    MMM_RuntimeStatus stRapid{};
    MMM_GetStatus(&stRapid);
    wprintf(L"Rapid30: apiOk=%d totalMs=%lu playing=%d activeSlot=%d deckLvl=%.3f\n",
        rapidApiOk ? 1 : 0, dtSwitch, stRapid.deckIsPlaying, stRapid.deckActiveSlot, stRapid.deckLevel);

    wprintf(L"\n=== Test 8: DSP Mode-Switch Spike & Lookahead Noise-Gate Self-Test ===\n");
    wchar_t dspReport[1024]{};
    int dspSelfTestOk = MMM_RunDspSelfTest(dspReport, 1024);
    wprintf(L"%ls\n", dspReport);

    DWORD t0 = GetTickCount();
    MMM_DeckStop();
    MMM_Stop();
    DWORD dt = GetTickCount() - t0;
    wprintf(L"\nMMM_DeckStop + MMM_Stop finished in %lu ms\n", dt);

    bool ok = (probedDur >= 1900 &&
               wfCount == 100 && wfDur >= 1900 && peakAvg > 0.3f &&
               st1.deckIsPlaying == 1 && st1.deckActiveSlot == 0 && st1.deckDurationMs >= 1900 &&
               std::isfinite(stEq.deckLevel) && stEq.deckLevel > 0.05f &&
               st1.deckPositionMs >= 600 && st1.deckLevel > 0.05f &&
               seekLiveOk == 1 && stSeekLive.deckPositionMs >= 1150 &&
               seekPausedOk == 1 && stP2.deckIsPaused == 1 &&
               stP1.deckPositionMs >= 350 && stP1.deckPositionMs <= 500 &&
               stP2.deckPositionMs == stP1.deckPositionMs &&
               stR.deckIsPaused == 0 && stR.deckPositionMs >= stP2.deckPositionMs &&
               st2.deckIsPlaying == 1 && st2.deckActiveSlot == 1 && monOk == 1 && pflTestOk && micMuteOk && bcastOk && recTestOk &&
               trimTestOk && masterGainOk && masterMuteOk && sfxTestOk && seqFadeOk && paceOk && moveRemapOk && guardIntact &&
               rapidApiOk && dtSwitch < 200 &&
               stRapid.deckIsPlaying == 1 && stRapid.deckActiveSlot == 1 && stRapid.deckLevel > 0.05f &&
               dspSelfTestOk == 1);
    wprintf(L"RESULT: %ls\n", ok ? L"PASS" : L"FAIL");
    return ok ? 0 : 1;
}
