# RIS drone localization

A drone carries a small 60 GHz FMCW radar and works out its own position from the echoes of reconfigurable intelligent surfaces (RIS) mounted at known places. No GNSS, no camera, no base station.

This repository holds a MATLAB model of the method and a Unity simulator in which the drone flies two complete missions, one through a street and one through a warehouse building.

![City mission in the Unity simulator](docs/images/unity-city.jpg)

The starting point is the paper by H. Kim et al., [RIS-Enabled Self-Localization with FMCW Radar](https://arxiv.org/abs/2503.21021) (2025), which shows the idea on real hardware with one fixed radar and one panel. We rebuilt its model in MATLAB and then extended it to a moving drone, three dimensions, several panels and blocked links. This is independent work; the authors of the paper are not involved and do not endorse it.

## What is in here

| Folder | Content |
|---|---|
| [`matlab/paper_model`](matlab/paper_model) | The setup of the paper: one static radar, one 16 x 4 panel, azimuth sweep, Monte Carlo runs |
| [`matlab/explorer`](matlab/explorer) | An app to change parameters and look at every step of the signal processing |
| [`matlab/drone_model`](matlab/drone_model) | Our extension: a drone in a warehouse with four panels, beam tracking, handover and a Kalman filter |
| [`matlab/bridge`](matlab/bridge) | TCP server that lets Unity use the MATLAB model for its measurements |
| [`unity`](unity) | The simulator: the same model in C#, two scenes, dashboard, recording and replay |
| [`docs`](docs) | How it works, comparison with the paper, assumptions, validation |

## Results

Root mean square error of the tracked 3D position, 16 x 16 panels, 20 dBm, ideal panels:

| Scenario | Flight | Panels | Track RMSE |
|---|---|---|---|
| Warehouse (MATLAB, median of 40 flights) | 25 s | 4 | 0.13 m |
| City (Unity, one flight) | 155 s | 29 | 0.18 m |
| Building (Unity, one flight) | 235 s | 20 | 0.13 m |

These figures come from simulation and from panels without hardware errors. With the element phase and pointing errors we assume in [docs/assumptions.md](docs/assumptions.md), the median error in the warehouse rises to 2 to 3 m. They should not be read as "better than the paper", which measured on real hardware. [docs/paper-comparison.md](docs/paper-comparison.md) explains the difference.

The C# code was checked against MATLAB, first with identical inputs (equal up to rounding) and then with many noisy flights. See [docs/validation.md](docs/validation.md).

| Building mission | Two panel sizes side by side |
|---|---|
| ![Building mission](docs/images/unity-building.jpg) | ![Compare mode](docs/images/unity-compare.jpg) |

The flight in the MATLAB warehouse, and the signals of one measurement in the MATLAB explorer:

| Flight path and track | Explorer |
|---|---|
| ![MATLAB flight path](docs/images/matlab-drone-path.png) | ![MATLAB explorer](docs/images/matlab-explorer.png) |

More figures and the data are in [docs/matlab-results.md](docs/matlab-results.md).

## Getting started

### MATLAB

Developed with R2025b. From the root of the repository:

```matlab
run('matlab/drone_model/main_drone.m')    % flight through the warehouse
run('matlab/paper_model/main_paper.m')    % setup of the paper; set numRuns = 100 for a quick look
addpath('matlab/explorer'); ExplorerApp;  % interactive app
```

Figures and data are written to a `Results` folder next to each script.

### Unity

1. Install Unity 2022.3.62f2 and add the `unity` folder as a project in Unity Hub.
2. Open `Assets/RIS/Scenarios/City/City.unity` or `Assets/RIS/Scenarios/Building/Building.unity`.
3. Press Play. Space pauses, N goes one step forward, Home starts again.

The simulator needs no MATLAB. To build a Windows program, use the menu `RIS > Build Windows player`.

### Unity with MATLAB measurements

Start the server in MATLAB and then choose the MATLAB engine in the settings of the simulator:

```matlab
addpath('matlab/bridge'); risBridgeServer()
```

The server listens on this computer only. The messages are described in [docs/bridge-protocol.md](docs/bridge-protocol.md).

## Tests

```matlab
runtests('matlab/tests'); runtests('matlab/bridge/tests')
```

In Unity: `Window > General > Test Runner > EditMode > Run All`.

## Documentation

- [How it works](docs/how-it-works.md): from the radar echo to the track, and how the code is organised
- [MATLAB results](docs/matlab-results.md): figures, tables and data
- [Comparison with the paper](docs/paper-comparison.md): what we could reproduce, what stayed open, what we changed
- [Assumptions and limits](docs/assumptions.md)
- [Validation](docs/validation.md)
- [Bridge protocol](docs/bridge-protocol.md)

## Citation

If this work is useful to you, please cite the paper first and this repository second. GitHub shows the entry from [CITATION.cff](CITATION.cff) under "Cite this repository".

```bibtex
@article{kim2025ris,
  title   = {{RIS}-Enabled Self-Localization with {FMCW} Radar},
  author  = {Kim, H. and Amani, N. and Keskin, M. F. and He, Z. S. and Gil, J. and Seco-Granados, G. and Wymeersch, H.},
  journal = {arXiv preprint arXiv:2503.21021},
  year    = {2025}
}
```

## Licence

[MIT](LICENSE), except for the items in [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).

This is a simulation for research and teaching. It has not been tested on a real aircraft and must not be used to navigate one.
