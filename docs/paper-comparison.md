# Comparison with the paper

Reference: H. Kim, N. Amani, M. F. Keskin, Z. S. He, J. Gil, G. Seco-Granados, H. Wymeersch, "RIS-Enabled Self-Localization with FMCW Radar", [arXiv:2503.21021](https://arxiv.org/abs/2503.21021), version 1, March 2025. Please read the original for the method and the experiment.

This page describes our reading of version 1 and what happened when we rebuilt the simulation from the published description. Where our result differs, the cause may be a detail that we do not know, or a mistake of ours. Corrections are welcome as an issue. Values attributed to the plots of the paper were read by eye and are approximate.

## What the paper contributes

It describes a signal processing chain with which a single FMCW radar finds its position from one RIS, without base stations. It shows the chain working on 60 GHz hardware over about 13 m and adds a simulator for transmit power, beam step and panel size. The hardware result is something that this repository does not have.

## Scope

| | Paper | This repository |
|---|---|---|
| Evidence | Experiment and simulation | Simulation only |
| Radar | Static, directly in front of the panel | Static (paper model), or on a drone at up to 5 m/s |
| Position | In the horizontal plane | 3D |
| Panels | One, 16 x 4 | 4, 20 or 29, normally 16 x 16, also 16 x 4 |
| Beams per position | 61, azimuth only | 35, azimuth and elevation, around the predicted direction |
| Time per position | 0.39 s (61 frames of 6.4 ms, our calculation) | 0.224 s |
| Tracking, change of panel, blocked links | Not part of the study | Yes |
| Position error | About 0.60 m (mean absolute error, simulation, 20 dBm) | 0.13 to 0.18 m (RMSE) with ideal panels, 2 to 3 m with assumed hardware errors |

The last row compares different things: another geometry, another panel, another error measure and, above all, other assumptions about the hardware. It does not rank the two.

## What we could reproduce

With the published parameters, our MATLAB model gives the expected distance profile: one peak from the body of the panel and one from its beam, about 12 dB stronger and shifted by the delay inside the panel. The distance error is a few millimetres. The trend for small panels is also there: when the panel has few elements, its beam becomes weaker than the echo of its own body and the angle estimate fails.

![Distance profile of our MATLAB model](images/matlab-distance-profile.png)

## What stayed open

| Topic | What we found | What we did |
|---|---|---|
| Chirp duration | The parameter table gives 50 ms. The published speed axis, the speed step and the IF bandwidth fit 50 µs. | Used 50 µs |
| Angle error | With the published equations and noise level we get almost no angle error from 10 dBm on, while the paper reports about 2° to 4°. We found no description of what else varies between its simulation runs. | Tested three possible causes, see below |
| Reference case | The case of 16 x 4 elements at 20 dBm appears in three plots. We read an angle error of about 2.6° in two of them and 4.8° in the third. The settings may differ in a way that we could not identify. | Compared each plot separately |
| Beam model | Eq. (1) applies the panel phase on the way in and out. A footnote describes hardware that steers only one way, which makes the beam twice as wide. | Implemented both |
| Delay inside the panel | The table gives 1.78 ns, which is 0.27 m. The marked peaks of the measurement are about 0.9 m apart. | Used the table value |

### The angle error

Noise alone hardly moves the estimate, because the neighbouring beam is clearly weaker than the best one. We therefore added three hardware effects to the model: a one-way beam, random phase errors of the elements and a random pointing error. Together they bring the position error to a similar level. The shape of the curve still differs: ours is nearly flat, while the published error falls steadily with more power. So the published curve probably contains an effect that our model does not have.

Mean absolute errors of our model, 16 x 4 panel, 100 runs per point, next to the values read from the paper:

| Transmit power | Published parameters | With assumed hardware errors | Paper (about) |
|---|---|---|---|
| 5 dBm | 0.01°, 0.01 m | 2.56°, 0.60 m | 4.2°, 1.0 m |
| 10 dBm | 0.00°, 0.003 m | 2.34°, 0.55 m | 3.4°, 0.8 m |
| 20 dBm | 0.00°, 0.003 m | 2.28°, 0.53 m | 2.6°, 0.6 m |
| 30 dBm | 0.00°, 0.003 m | 2.29°, 0.54 m | 1.9°, 0.5 m |

![Position error against transmit power, beam step and panel size](images/matlab-position-error.png)

To repeat the comparison, run `main_paper.m` with `modelPreset = 'paper'` and with `'calibrated'`, then `compare_presets`. The effects are tested one by one in `matlab/tests/study_angle_error.m`.

## What we added

| Limit of a static setup | Extension | Effect in our simulation |
|---|---|---|
| Azimuth only | Beams in azimuth and elevation | 3D position |
| A full 2D sweep has 2501 beams and takes 16 s | 35 beams around the direction predicted by the filter | 0.224 s per position |
| Radar stands still | Position updated for every beam | Flight at 3 to 5 m/s |
| One panel | Several panels, change of panel with hysteresis | Complete coverage of the scene |
| Every measurement stands alone | Kalman filter that also rejects implausible positions | Continuous track |
| 4 rows give a beam 26° high | 16 rows, 6.4° in both directions | Track error in the warehouse 0.35 m to 0.13 m |
| Free line of sight | Links blocked by buildings, racks and vehicles | Change of panel, prediction, renewed search |

One result matters for anybody who moves the radar away from the axis of the panel: with the two-way beam of Eq. (1) and elements half a wavelength apart, a second beam of equal strength appears inside the ±45° sweep as soon as the direction exceeds 17°. The angle is then ambiguous. The setup of the paper does not meet this case because the radar is at 0°. The one-way beam does not have the problem, so it is our default.
