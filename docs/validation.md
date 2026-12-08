# Validation: Unity against MATLAB

Does the C# code give the same results as the MATLAB functions in `matlab/drone_model` (`tcSweep`, `tcRunMission`, ...)?

Scenario everywhere: the warehouse of the MATLAB model (30 x 20 x 8 m, four corner panels, figure eight, 25 s of flight), because it is the only one with a MATLAB reference.
MATLAB R2025b Update 1, Unity 2022.3.62f2.

**Result.** With the same inputs, C# and MATLAB agree to rounding errors (section 1). With noise, 200 missions of Unity and 40 of MATLAB per case show no difference beyond chance in any of the 45 comparisons (section 2).
The first comparison did show differences. They came from an approximation of the noise in `SpectralEngine`, which has since been corrected, and from a rule that differs on purpose (section 3).

## 1. The same inputs give the same numbers

`matlab/bridge/validation/risValidate.m` writes MATLAB's values to `matlab_reference.json`; `ValidationTests.cs` computes them again in C#. These tests belong to the normal EditMode tests.

| Part | What is compared | Largest difference |
|---|---|---|
| Link budget | power of the RIS path (16x4, 16x16) and of the panel body at 4 distances | 0 dB |
| Path of the drone | position / velocity | 6.5e-14 m / 2.0e-12 m/s |
| Geometry | distance and angles to the panels | 2.8e-13 deg |
| Panel choice and beam windows | chosen panel, beam directions | equal |
| `SpectralEngine`, 30 noiseless windows | power of every beam | 1.7e-11 (relative) |
| | best beam and Doppler bins | equal |
| `FullDspEngine`, 3 of these windows | power of every beam | 1.1e-11 (relative) |
| `Tracker`, 4 whole missions of 112 windows, fed with the measurements of MATLAB | active panel, beam windows, accepted or rejected | equal |
| | position of the track | 8.7e-11 m |
| | variances of the filter | 1.6e-10 (relative) |

So the model, the signal chain and the tracking loop are the same to rounding errors.

## 2. Whole missions, each side with its own noise

The random generators differ, so one mission of MATLAB cannot be repeated in Unity. Many missions are compared instead: median and, in brackets, the range of the middle 80 %.
p is the two-sided rank sum test: the probability of a difference at least this large if both sides had the same distribution. The tables have 45 tests, so about two p values below 0.05 are expected by chance alone; the test fails below 0.001.
Every mission sets its filter from 20 static windows, as `main_drone.m`. Unity uses the `SpectralEngine`. A track that left the covered volume keeps its last panel on both sides, as in MATLAB (see section 3). "Calibrated": 60 deg element phase error and 2.5 deg pointing error.

<!-- tables: written by ValidationTests.MonteCarlo_WritesTheTables -->

### 16x16 one-way

| Figure | MATLAB (40 missions) | Unity (200 missions) | p |
|---|---|---|---|
| Error of the acquisition [m] | 0.049 (0.049 to 0.049) | 0.049 (0.049 to 0.049) | 1.00 |
| Position RMSE, raw fix [m] | 0.144 (0.137 to 0.147) | 0.142 (0.138 to 0.147) | 0.83 |
| Position RMSE, track [m] | 0.129 (0.120 to 0.131) | 0.125 (0.120 to 0.132) | 0.50 |
| Height RMSE, raw fix [m] | 0.085 (0.084 to 0.087) | 0.085 (0.084 to 0.087) | 0.78 |
| Height RMSE, track [m] | 0.075 (0.073 to 0.078) | 0.075 (0.072 to 0.077) | 0.74 |
| Largest error of the track [m] | 0.35 (0.35 to 0.35) | 0.35 (0.35 to 0.35) | 0.21 |
| Mean NEES (3 is ideal) | 5.52 (4.70 to 5.70) | 4.96 (4.68 to 5.68) | 0.59 |
| Handovers | 5 (5 to 5) | 5 (5 to 5) | 1.00 |
| Rejected fixes | 0 (0 to 0) | 0 (0 to 0) | 1.00 |
| Missions with a track error above 1 m | 0 of 40 (0 %) | 0 of 200 (0 %) | |

### 16x4 one-way

| Figure | MATLAB (40 missions) | Unity (200 missions) | p |
|---|---|---|---|
| Error of the acquisition [m] | 0.501 (0.501 to 0.589) | 0.501 (0.501 to 0.589) | 0.09 |
| Position RMSE, raw fix [m] | 0.474 (0.440 to 0.521) | 0.473 (0.446 to 0.517) | 0.98 |
| Position RMSE, track [m] | 0.349 (0.316 to 0.384) | 0.344 (0.308 to 0.376) | 0.16 |
| Height RMSE, raw fix [m] | 0.452 (0.417 to 0.501) | 0.448 (0.419 to 0.494) | 0.81 |
| Height RMSE, track [m] | 0.320 (0.286 to 0.352) | 0.313 (0.276 to 0.347) | 0.05 |
| Largest error of the track [m] | 0.97 (0.74 to 1.24) | 0.91 (0.67 to 1.20) | 0.10 |
| Mean NEES (3 is ideal) | 9.21 (3.96 to 12.60) | 8.75 (2.66 to 11.98) | 0.05 |
| Handovers | 5 (5 to 5) | 5 (5 to 5) | 1.00 |
| Rejected fixes | 0 (0 to 0) | 0 (0 to 0) | 0.44 |
| Missions with a track error above 1 m | 18 of 40 (45 %) | 74 of 200 (37 %) | |

### 16x16 round trip

| Figure | MATLAB (40 missions) | Unity (200 missions) | p |
|---|---|---|---|
| Error of the acquisition [m] | 0.049 (0.049 to 0.049) | 0.049 (0.049 to 0.049) | 0.65 |
| Position RMSE, raw fix [m] | 0.132 (0.132 to 0.132) | 0.132 (0.132 to 0.132) | 0.82 |
| Position RMSE, track [m] | 0.117 (0.117 to 0.117) | 0.117 (0.117 to 0.117) | 0.70 |
| Height RMSE, raw fix [m] | 0.084 (0.084 to 0.084) | 0.084 (0.084 to 0.084) | 0.21 |
| Height RMSE, track [m] | 0.075 (0.075 to 0.075) | 0.075 (0.075 to 0.075) | 0.62 |
| Largest error of the track [m] | 0.32 (0.32 to 0.32) | 0.32 (0.32 to 0.32) | 0.80 |
| Mean NEES (3 is ideal) | 4.33 (4.32 to 4.35) | 4.33 (4.32 to 4.35) | 0.51 |
| Handovers | 5 (5 to 5) | 5 (5 to 5) | 0.65 |
| Rejected fixes | 0 (0 to 0) | 0 (0 to 0) | 0.65 |
| Missions with a track error above 1 m | 0 of 40 (0 %) | 1 of 200 (1 %) | |

### 16x16 one-way, calibrated

| Figure | MATLAB (40 missions) | Unity (200 missions) | p |
|---|---|---|---|
| Error of the acquisition [m] | 0.610 (0.254 to 1.050) | 0.567 (0.251 to 0.975) | 0.18 |
| Position RMSE, raw fix [m] | 2.963 (0.727 to 11.790) | 2.729 (0.694 to 9.229) | 0.71 |
| Position RMSE, track [m] | 2.741 (0.715 to 13.715) | 2.424 (0.641 to 10.580) | 0.71 |
| Height RMSE, raw fix [m] | 0.717 (0.415 to 3.474) | 0.760 (0.382 to 2.859) | 0.82 |
| Height RMSE, track [m] | 0.795 (0.338 to 4.021) | 0.774 (0.299 to 4.166) | 0.92 |
| Largest error of the track [m] | 9.07 (1.62 to 28.78) | 7.62 (1.70 to 23.20) | 0.77 |
| Mean NEES (3 is ideal) | 7099.17 (48.17 to 398559.75) | 2563.11 (46.33 to 420954.43) | 1.00 |
| Handovers | 5 (4 to 7) | 5 (4 to 6) | 0.15 |
| Rejected fixes | 6 (0 to 39.2) | 9 (0 to 38) | 0.88 |
| Missions with a track error above 1 m | 39 of 40 (98 %) | 200 of 200 (100 %) | |

### 16x4 one-way, calibrated

| Figure | MATLAB (40 missions) | Unity (200 missions) | p |
|---|---|---|---|
| Error of the acquisition [m] | 0.690 (0.559 to 1.622) | 0.723 (0.501 to 1.684) | 0.87 |
| Position RMSE, raw fix [m] | 6.015 (2.293 to 12.335) | 7.727 (2.919 to 12.808) | 0.29 |
| Position RMSE, track [m] | 6.734 (1.691 to 13.280) | 8.278 (2.405 to 13.840) | 0.23 |
| Height RMSE, raw fix [m] | 1.900 (1.147 to 3.440) | 1.957 (1.174 to 3.354) | 0.74 |
| Height RMSE, track [m] | 2.597 (0.908 to 4.071) | 2.806 (0.864 to 4.803) | 0.50 |
| Largest error of the track [m] | 13.80 (5.53 to 27.47) | 19.71 (8.30 to 30.50) | 0.12 |
| Mean NEES (3 is ideal) | 1763.48 (16.44 to 4572.57) | 1719.86 (60.54 to 7270.69) | 0.40 |
| Handovers | 5 (4 to 7) | 5 (4 to 7.1) | 0.49 |
| Rejected fixes | 20.5 (1.9 to 36.2) | 22 (4 to 41) | 0.22 |
| Missions with a track error above 1 m | 40 of 40 (100 %) | 200 of 200 (100 %) | |

<!-- end of the tables -->

What the tables say:

- 16x16 one-way: the track has an RMSE of about 0.13 m, 16x4 about 0.35 m, the height being the weak direction of 16x4. Both programs agree within a few millimetres.
- With the calibrated impairments nearly every mission has a track error above 1 m at some time, in MATLAB as in Unity, and the median RMSE is several metres. The search for lost tracks of the Unity version is off here.
- The mean NEES is above 3 in MATLAB too (5.5 and 9.2): the filter is too confident in both programs. This is a property of the algorithm, not an error of the port.

## 3. What the comparison found

| Cause | Effect | Now |
|---|---|---|
| `SpectralEngine` drew independent noise for every DFT bin. Neighbouring bins overlap (window, zero padding: correlation 0.91, 0.67, 0.39), and the power of a beam is the mean of five of them. Its fluctuation was too small by a factor of 1.9. | Unity chose the right beam too often. 16x4: raw RMSE 0.428 m instead of 0.474 m, track error above 1 m in 19 % of the missions instead of 45 %. | Corrected (`SpectralNoise`). 0.473 m and 37 %. Beam power against `FullDspEngine`: mean within 0.2 %, standard deviation within 2 % (`EngineTests`). |
| No panel covers the predicted position: Unity lets the track coast, MATLAB keeps the last panel. | Only after a lost track. 16x4 calibrated: median RMSE of the track 12.9 m instead of 6.7 m. | Kept on purpose. The test uses the rule of MATLAB, so that everything else is compared. |

What the correction changed in the scenes (seed 2025, 16x16): City track RMSE 0.184 to 0.181 m, Building 0.131 to 0.129 m.

## 4. What differs on purpose or is not covered

- Random numbers: C# has its own generator.
- `SpectralEngine` computes the spectrum only around the peaks and draws the largest value of the remaining noise from its distribution; with noise alone its beam power is about 7 % too high. `FullDspEngine` computes everything as `tcSweep`, but is too slow for hundreds of missions: it is compared in section 1 only.
- No usable panel: Unity lets the track coast, MATLAB keeps the last panel. See section 3.
- The search after an outage does not exist in MATLAB. It is off in these tests and on in the City and Building scenes.
- City, Building, weather and changing blockage have no MATLAB reference. They use the same Core code, but their results are results of this simulation only.
- MATLAB is itself a simulation. Agreement says that the port is right, not that a real radar would reach these errors.

## 5. How to repeat it

1. In MATLAB, in `matlab/bridge/validation`: `parpool('Processes', 8); risValidate()`. It writes `matlab_reference.json` and `matlab_montecarlo.json`.
2. In the Test Runner of Unity (EditMode): `ValidationTests`. `MonteCarlo_WritesTheTables` (about a minute) is explicit: select it by name. It writes the tables of section 2 into this file.
