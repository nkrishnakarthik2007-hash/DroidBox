# SoundPool compatibility work

## Current finding

The pinned runtime source contains an AudioTrack PCM output path:

- `src/dvm/dvm_runtime.c` registers AudioTrack constructors, play/stop/pause/write and volume methods.
- `src/dvm/dvm_media.c` owns PCM tracks and the shared output mixer.
- `src/dvm/dvm_media.h` exposes track create, play, write, volume, flush and destroy operations.
- `src/dvm/platform_classes.h` lists SoundPool class names, but the audited runtime method tables do not contain a SoundPool implementation.

This explains why a class-name inventory entry alone does not make SoundPool work.

## Test added to DroidBox

The Android smoke-test app now has a **Run SoundPool compatibility test** button. It creates a short WAV file in app-private storage and exercises:

1. SoundPool construction and asynchronous load callback.
2. Playback and stream ID.
3. Pause, autoResume and resume.
4. Per-stream volume and playback rate.
5. Stop, unload and release.

The test logs use the tag `DroidBoxSoundPoolTest`. The normal smoke test does not run this probe automatically, so existing baseline checks are not made dependent on SoundPool support.

## Implementation requirements

A real implementation must not return fake success for methods that do nothing. It needs:

- Per-SoundPool configuration (max streams, stream type/attributes and API constructor variants).
- Stable sample IDs and stream IDs with correct invalid-ID handling.
- Asynchronous load completion and listener callback delivery.
- Decoded sample storage and a mixer path that can mix multiple active streams.
- Loop counts, left/right volume, playback rate, priority and stream lifecycle.
- Correct pause/resume/autoPause/autoResume/stop/unload/release semantics.
- Safe ownership and synchronization when guest threads load, play or release samples.

The existing AudioTrack PCM mixer is a possible integration point, but it is not itself a SoundPool mixer. Do not wire SoundPool into it until the mixer’s locking, lifetime, format conversion and timing behavior have been reviewed.

## Acceptance criteria

- The focused probe logs PASS for every API stage.
- Repeated load/play/stop/unload/release cycles do not leak or crash.
- Two simultaneous streams can be heard/mixed and obey independent volume and playback rate.
- Invalid IDs and calls after release produce Android-compatible failures rather than false success.
- Existing AudioTrack and baseline runtime smoke tests remain green.
- Hunter Assassin is retested separately; passing this probe alone does not establish that the game works.


## Pinned-source audit (2026-12-02)

The audit was performed against Lunaria commit `1d538e7e0ddab3074131cfbce6f9d0825764316e`, not against a moving upstream branch.

- `src/dvm/platform_classes.h` contains descriptors for `SoundPool`, `SoundPool$Builder`, `SoundPool$OnLoadCompleteListener` and related helper classes.
- A case-sensitive search of the complete pinned `src/dvm/dvm_runtime.c` found no SoundPool method implementation or method-table entry.
- The AudioTrack method table is present in `src/dvm/dvm_runtime.c` (around lines 84965-84993) and includes constructor, play, stop, release, write, pause, flush and volume methods.
- AudioTrack delegates PCM output to `luna_at_create`, `luna_at_play`, `luna_at_write`, `luna_at_volume`, `luna_at_flush` and `luna_at_destroy`.
- `src/dvm/dvm_media.h` is currently centered on image/video/media codec interfaces; it does not expose a SoundPool sample mixer API.

### Engineering implication

Do not implement SoundPool as a thin alias to one AudioTrack per stream without checking the shared output-device design. That could create multiple device outputs, incorrect stream mixing, and lifecycle races. First inspect the complete `luna_audio_track` implementation and host output callback, then choose one shared mixer with per-stream cursors and gain/rate state. Keep guest DVM object handling in `dvm_runtime.c` and keep decoded sample/mixer state independent of DVM heap references where practical.

The test button is a compatibility probe only. A green APK build proves the Java test harness compiles; it does not prove that SoundPool works in the runtime.


## Expanded probe coverage (commit 98e38b6)

The focused Android probe now requests two streams from the same loaded WAV sample and checks that both calls return positive, distinct stream IDs. It also exercises per-stream priority, loop count, volume and playback rate, along with pause/resume, autoPause/autoResume, stop, unload and release.

The probe APK compiled successfully in GitHub Actions run `46910323542` (artifact `15622035359`). This is compile evidence only: the CI job builds and uploads the APK but does not launch it inside the Lunaria runtime. The runtime build and installer workflows are separate and still need to finish.

The current probe is an API/lifecycle smoke test. It does **not** yet verify that two PCM streams are audibly mixed, that their playback cursors advance at the requested rates, or that pause/resume and looping produce correct audio. Those require runtime execution and output/mixer assertions after the implementation exists.
