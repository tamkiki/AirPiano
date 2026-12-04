# AirPiano

A seven-key music game made with **Unity 2022.3.39f1**. Play with a keyboard, mouse, or Arduino Mega 2560 and an ultrasonic sensor. Hand-drawn flowers respond to playing, with animated clouds behind them.

Choose **Free Mode** to play freely using **1-7**, **A S D F G H J**, or the on-screen keys. Your notes are recorded automatically: use **Replay** to hear your playing or **New take** to start again. Choose a song through **Song practice**, turn **Practice ON** to follow the highlighted keys, or use **Guidance** to watch and hear the melody. In **Game Mode**, choose a level and speed, then press **Start playing**. Wait for the countdown and press the yellow key on the beat. Correct hits earn points, missed notes earn none, and wrong keys give red feedback without subtracting points. View your score after the run and review previous attempts in **My progress**.

## Open the project

1. Download the source ZIP and extract it completely, or clone the repository.
2. In Unity Hub, choose **Add > Add project from disk**.
3. Select the folder containing **Assets**, **Packages**, and **ProjectSettings** together. In a multi-project checkout, select this Unity project folder, not the outer workspace.
4. Open with **Unity 2022.3.39f1** and allow package/asset import to finish.
5. The editor helper opens HandDrawnGarden on first import. If needed, open [HandDrawnGarden.unity](Assets/Scenes/HandDrawnGarden.unity) manually.
6. Press **Play**.

The included package configuration restores the UI dependencies. Keep the referenced TextMesh Pro package archive in Packages. Arduino is optional; keyboard and mouse playing work without it.

## Software

The project separates scene design from game behavior. Artwork and UI layouts are configured in the Unity scene, while C# scripts handle interaction and gameplay. **BloomApp** coordinates input, song selection, recording, and playback. **BloomChallenge** manages each challenge, and **BloomChallengeEngine** handles timing judgments and scoring. **BloomAudio** prepares and plays instrument sounds, while the **Music** scripts provide song data and timing. **BloomFeedback** stores visual feedback states, which the keyboard UI and **FlowerVisual** read to update colors and animations. **ArduinoInput** receives sensor messages and passes them to the same input path used by the game.

## Hardware

The included [Arduino IDE sketch](Arduino/AirPiano7Notes/AirPiano7Notes.ino) uses an HC-SR04 with **Trig D10**, **Echo D11**, **VCC 5V**, **GND GND**, and **9600 baud**. Select Mega 2560 in Arduino IDE. Upload with Unity disconnected, close Serial Monitor, then choose the actual port in the game's Settings and click **Connect Arduino**. COM3 is only the initial Windows preference; automatic connection is off. See the [hardware setup guide](Arduino/README-Mega2560.md). The firmware compiles and simulated interface checks pass; current checks do not replace physical sensor testing.
