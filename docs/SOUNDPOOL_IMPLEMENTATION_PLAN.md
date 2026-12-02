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
