# Assumptions and limits

Values without a source in the paper had to be chosen. They are listed here with their reason and with what changes if they are wrong.

## Setup of the paper (`matlab/paper_model`)

| Assumption | Reason | If it is wrong |
|---|---|---|
| Chirp duration 50 µs | Fits the other published values, see [paper-comparison.md](paper-comparison.md) | Speeds and timing change |
| Sample period = chirp duration / 600 | The samples fill the chirp; gives the published distance axis | The longest distance changes |
| Element spacing of half a wavelength | Usual for such arrays | Beam width and side lobes change |
| One additional reflector: the body of the panel, 19 m² | Radar cross section from the parameter table | More objects give more false peaks |
| Random phase per path and per run | The path gain is complex and its phase is not given | Small effect |
| Doppler DFT with 128 instead of 4793 points in repeated runs | 37 times faster, same angle and distance (tested) | Coarser speed only |

## Hardware errors ("calibrated" cases)

These values are guesses, chosen so that the position error reaches the level of the published curve. They have not been measured.

| Assumption | Value |
|---|---|
| Only the transmit beam of the panel is steered | One-way beam |
| Random phase error of every panel element | 60° (standard deviation) |
| Random pointing error of the panel per measurement | 2.5° (standard deviation) |

## Drone in the warehouse (`matlab/drone_model`)

| Assumption | Reason | If it is wrong |
|---|---|---|
| 30 x 20 x 8 m, one panel in each corner at 4 m | All distances below 25.9 m, nearly every place seen by two panels | Larger halls need more panels |
| 16 x 16 elements per panel | Height needs a narrow beam in elevation too | With 16 x 4 the track error is about three times larger |
| 3 m/s, drone stands still during one frame of 6.4 ms | It moves 1.9 cm, less than the range resolution | Blurred peaks at high speed |
| No time lost between two beams | Switching time unknown | Every millisecond per beam adds 35 ms per position |
| One panel works at a time, the others only reflect | Keeps the signals apart | Needs coordination between drone and panels |
| No echoes from walls, floor and shelves | No data | False peaks and larger errors |
| Position and orientation of the panels are known exactly | Surveyed once during installation | 1° of rotation is 17 cm at 10 m |
| The radar antenna sees all directions equally well | Keeps the published antenna gain | Some panels become weak |
| Flight starts with a hover at a roughly known place | Selects the first panel | All panels would have to be tried |
| Measurement noise of the filter from 20 static windows | Same settings as the flight | Filter too confident or too careful |

## City and building (`unity`)

| Assumption | Value |
|---|---|
| Blocked links | A link is either free or fully blocked, no diffraction |
| Weather | 15 dB/km for oxygen, 3 dB/km more in light rain, 10 dB/km more in heavy rain; off by default |
| GNSS in the street | Jumping offsets of 5 to 30 m plus noise; only for comparison, the radar track does not use it |
| Search after a lost track | Wider and coarser beam window; own addition, can be switched off |
| Streets, building, routes, traffic | Invented for the simulation, no real place |

## Known limits

- Everything is simulated. There was no experiment.
- Multipath is missing. In a warehouse full of metal racks this matters, and errors would probably grow.
- The result depends strongly on the quality of the panels. With the hardware errors above, the median track error is 2 to 3 m with 16 x 16 panels.
- The filter is too confident: the mean NEES is about 5 where 3 would be right. The angle is rounded to the beam grid, and this error stays the same while the drone hovers, but the filter takes it for random noise.
- Fast turns close to a panel can move the drone out of the beam window. A figure of eight at 6 m/s loses the track.
- Only one drone measures. Interference between several radars is not modelled.

## Ideas for later

Interpolating the angle between neighbouring beams, distances to two panels at once, an IMU in the filter, a multipath model, and measurements on a real panel.
