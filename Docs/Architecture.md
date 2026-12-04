# Architecture and task flows

This document describes the hand-drawn edition. File names refer to `Assets/Scripts`.

## Scene and components

The saved scene is `Assets/Scenes/HandDrawnGarden.unity`. Images, cloud animations, UI controls and their layout are authored in the scene. Gameplay code binds to these objects at startup.

| Component or class | Responsibility |
| --- | --- |
| `Core/AirPianoScene.cs` | Assigns the scene layout to BloomApp before initialization. |
| `Core/AirPianoSceneLayout.cs` | Stores references to managers, camera, Canvas, UI groups and garden view. |
| `Core/BloomApp.cs` | Coordinates input, song selection, recording, playback and visual state. |
| `Core/BloomScenePresentation.cs` | Part of BloomApp; binds UI, garden view and viewport, and supports edit-time preview. |
| `Core/BloomAppRecovery.cs` | Part of BloomApp; handles focus pause/resume and audio recovery. |
| `Gameplay/BloomChallenge.cs` | Owns a run, its speed, chart and saved results. |
| `Gameplay/BloomChallengeEngine.cs` | Pure timing, judgment, progress and scoring rules. |
| `Gameplay/BloomFeedback.cs` | Stores per-key feedback states and expiration times. |
| `Gameplay/BloomAttemptHistory.cs` | Stores recent local attempts. |
| `Audio/BloomAudio.cs` | Prepares, caches and schedules instrument audio clips. |
| `Arduino/ArduinoInput.cs` | Serial transport, protocol parser and zone-entry gate. |
| `Presentation/HandDrawnGarden/HandDrawnGardenView.cs` | Connects the garden to App and exposes flower references/positions. |
| `Presentation/HandDrawnGarden/FlowerVisual.cs` | Updates each flower's scale and tint from playing state. |

Files declaring `partial class BloomApp` form one component. The same applies to the partial BloomUI files; do not attach a separate component for every source file. Music data classes and helpers are not MonoBehaviours.

## 1. Free play

1. `UI/Menus/BloomUIModeMenus.SelectMode(false)` restores the Free Mode context and switches practice off.
2. Screen presses enter through `Input/BloomPianoKeyInput.OnPointerDown()`. Computer keys are read by `BloomApp.Update()`. Serial notes arrive through `ArduinoInput.Note`.
3. All paths reach `BloomApp.TriggerNote()`. App checks eligibility, captures pitch/instrument settings and records the note offset.
4. `QueueNote()` and `ScheduleSound()` pass the sound to `BloomAudio.ToneAt()`.
5. App updates Glow and feedback. Keyboard and flower scripts read those states.
6. `StartReplay()` queues recorded notes with their saved offsets and settings. `NewTake()` resets the performance and clears the take.

## 2. Song practice and Guidance

1. `UI/Menus/BloomUISongSelection.OpenFreeSongSelection()` opens the song list.
2. The selected row calls `BloomApp.SelectSong(index, true)`. App stores the index and resets GuideStep.
3. The Practice button calls `SetGuide()`. The target is `SelectedSong.Notes[GuideStep]`.
4. `TriggerNote()` compares the input against that target. Correct input advances GuideStep; wrong input retains it. Practice has no challenge score or fixed deadline.
5. Guidance uses `BloomUIModeMenus.ListenToSong()` -> `BloomApp.StartDemo()` -> `new BloomGuidancePhrase(SelectedSong)`.
6. The phrase uses the original song reference for demonstration timing. App queues the selected song's pitches against that timing and plays them through Audio.
7. Guidance and Replay block live performance until playback is stopped or completed.

## 3. Game challenge

1. Game Mode opens a dropdown. Selection does not start the run.
2. `BloomApp.SelectSong()` stores the song. `BloomChallenge.CycleSpeed()` changes the speed.
3. `BloomChallenge.RebuildChart()` creates `BloomChart(app.SelectedSong, Profile, Speed)`.
4. Start Playing calls `BloomChallenge.StartRun()`, prepares sounds and starts `Engine.Start()` with a three-second countdown.
5. Input travels through `BloomApp.TriggerNote()` -> `BloomChallenge.Submit()` -> `BloomChallengeEngine.Submit()`.
6. `BloomChallenge.Update()` also calls `Engine.Tick()` through Advance, so unanswered targets expire.
7. The engine raises Judged; `BloomApp.ReceiveJudgment()` updates `BloomFeedback.Apply()`.
8. The engine creates `BloomRunResult` in Finish. Challenge saves the attempt; UI displays it after the result presentation delay.

See [Scoring](Scoring.md) for formulas, windows and star thresholds.

## Music loading

```text
BloomApp.Awake()
  -> BloomCatalog.Initialize()
     -> load Scores/catalog.json and MIDI resources
     -> BloomMidi.Parse(): original BloomSong
     -> retain original reference
     -> BloomArrangement.Refine(): game arrangement
     -> BloomSongs.Add(): available song list
```

`BloomSongs.cs` defines BloomSong, BloomSongs, BloomAirProfile and BloomChart. Selecting a song reads the prepared list; it does not parse MIDI again. `BloomGuidancePhrase` creates demonstration onset/duration data, while BloomChart creates challenge timing using speed and movement assumptions.

## Audio preparation and playback

- `BloomInstruments.cs`: instrument IDs, names and descriptions.
- `BloomTuning.cs`: recorded-sample reference frequencies, loaded from tuning data.
- `BloomSampleBank.cs`: guitar/Kantele recordings and resampling.
- `BloomSoundPreparation.cs`: part of App; asks Audio to prepare required sounds in advance.
- `BloomAudio.cs`: piano resampling, clip cache, voice pool and scheduled playback.
- `BloomVoiceRelease.cs`: smooth release of voices stopped before their natural end.

Preparation calls Audio, not the other way around. During playing, App calls Audio directly; PrepareTone uses a cached clip or creates it if absent. Tuning supplies source frequencies; BloomData supplies target frequencies.

## Visual feedback and UI

`UI/Keyboard/BloomUIKeyFeedback.cs` updates key colors and status text. `BloomPianoKeyInput.cs` animates the pressed key. FlowerVisual reads Glow for scale and UI key state for tint. BloomFeedback stores states; it does not render them or calculate scores.

| UI location | Purpose |
| --- | --- |
| `UI/BloomUI.cs` | Main initialization and refresh entry point. |
| `UI/BloomUIDesign.cs` | Binds functionality to saved scene controls. |
| `UI/AirPianoInterface.cs` | Designer-editable appearance resources and colors. |
| `UI/BloomUIChallengeFeedback.cs` | Run HUD and results. |
| `UI/Menus` | Modes, Settings/history, songs, instruments, help and pause. |
| `UI/Keyboard` | Keyboard appearance and state display. |
| `UI/Display` | Viewport and display quality. |

Editor scripts support authoring, validation, tests and Windows builds. They are excluded from the built player. Test reports and generated output remain local.
