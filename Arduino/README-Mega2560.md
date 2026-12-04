# Arduino Mega 2560 firmware

Open `AirPiano7Notes/AirPiano7Notes.ino` in Arduino IDE. Select **Arduino Mega or Mega 2560**, processor **ATmega2560**, and the actual USB serial port (**COM3** on this workstation).

## Wiring

| HC-SR04 | Mega 2560 |
| --- | --- |
| VCC | 5V |
| GND | GND |
| TRIG | D10 |
| ECHO | D11 |

## Upload and connect

1. Connect the board with a USB data cable.
2. In Unity, disconnect Arduino. Close any other serial monitor using the port.
3. In Arduino IDE, verify and upload the sketch.
4. For diagnostics, open Serial Monitor at **9600 baud**. Close it before connecting Unity.
5. In Unity, select the port and click **Connect Arduino**. DTR resets the board; allow about two seconds for startup.

Communication is 9600 baud, 8N1. Unity does not automatically claim the port on normal startup.

## Distance mapping

| Distance | Keyboard key | NOTE ID |
| --- | --- | --- |
| 2-5 cm | A | 0 |
| 5-10 cm | S | 1 |
| 10-16 cm | D | 2 |
| 16-20 cm | F | 3 |
| 20-24 cm | G | 4 |
| 24-30 cm | H | 5 |
| 30-35 cm | J | 6 |

Intervals include the lower boundary and exclude the upper boundary when no zone is held. The first nominal 0-5 cm lane starts at 2 cm because closer echoes are invalid. Invalid echoes, distances below 2 cm and distances at or above 35 cm release the key before applying hysteresis.

The firmware uses a three-sample median filter, two confirmations, 1.5 cm boundary hysteresis and 60 ms sampling. A held zone remains selected up to 1.5 cm beyond its nominal internal boundaries, so transition distances depend on the direction of movement. Holding a zone does not repeat a note; leave and re-enter to repeat it.

Unity still uses the existing conservative 10 cm-per-lane timing budget for challenge pacing; this firmware update does not change song timing, scores or the 250 ms scoring offset. Unity accepts zone IDs from the firmware rather than calculating them again from distance.

LED pins for A through J are D8, D7, D6, D5, D4, D3, D2. Outputs are active-low, matching the supplied installation. Each new zone flashes for 120 ms using a non-blocking timer. Set LedOn=HIGH and LedOff=LOW for pin-to-resistor-to-LED-to-GND wiring.
