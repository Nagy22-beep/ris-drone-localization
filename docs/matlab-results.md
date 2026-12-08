# MATLAB results

All figures on this page were produced by the code in this repository with MATLAB R2025b and base seed 2025. The numbers behind them are in [`docs/data`](data).

## Setup of the paper

`matlab/paper_model/main_paper.m`: static radar 13.38 m in front of one 16 x 4 panel, 20 dBm, 61 beams.

| Single measurement | Value |
|---|---|
| Estimated direction | 0.0° (true 0.0°) |
| Estimated distance | 13.383 m (true 13.380 m) |
| Peak of the beam / of the panel body | 13.65 m / 13.39 m, 12.5 dB apart |

The beam appears 0.27 m behind the panel because of the delay inside it. The software subtracts this delay.

| Average power of each beam | Distance profile of the best beam |
|---|---|
| ![Average power of each beam](images/matlab-beam-power.png) | ![Distance profile](images/matlab-distance-profile.png) |

![Distance and velocity map](images/matlab-distance-velocity-map.png)

### Many runs

100 runs per point. "Assumed hardware errors" are 60° of phase error per element, 2.5° of pointing error and a one-way beam, see [assumptions.md](assumptions.md). The grey values were read from the plots of the paper. The differences are discussed in [paper-comparison.md](paper-comparison.md).

![Position error against transmit power, beam step and panel size](images/matlab-position-error.png)

Data: [paper_model_montecarlo.csv](data/paper_model_montecarlo.csv)

## Drone in the warehouse

`matlab/drone_model/main_drone.m`: 25 s of flight at 3 m/s through a hall of 30 x 20 x 8 m, four panels, 112 beam windows, ideal panels.

| Case | Single positions, RMSE | Track, RMSE | Start error | Changes of panel |
|---|---|---|---|---|
| 16 x 16, one-way beam | 0.142 m | 0.125 m | 0.05 m | 5 |
| 16 x 4, one-way beam | 0.503 m | 0.365 m | 0.50 m | 5 |
| 16 x 16, two-way beam of Eq. (1) | 0.132 m | 0.117 m | 0.05 m | 5 |

These are single flights. The spread over 40 flights is in [validation.md](validation.md).

![Flight path, single positions and track](images/matlab-drone-path.png)

![Position error, height and active panel over time](images/matlab-drone-errors.png)

![RMSE of the three cases](images/matlab-drone-cases.png)

Data: [drone_flight_16x16.csv](data/drone_flight_16x16.csv), one line per beam window

The 16 x 4 panel is worse because its beam is 26° high. Most of its error is in the height.

## Explorer

`ExplorerApp` shows every step of one measurement and repeats the runs above with other parameters.

![Signals tab of the explorer](images/matlab-explorer.png)
