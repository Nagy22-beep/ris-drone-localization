# How it works

## The idea

A radar that flies with the drone sees many echoes but does not know which object sent them back. A RIS panel solves this. It stands at a known place and sends the radar signal back with a beam that it steers step by step through a set of known directions. The echo delay gives the distance to the panel. The beam with the strongest echo gives the direction from the panel to the drone. Distance and direction from a known point are a position.

The panels are active: they amplify the signal before they send it back.

## One measurement

The signal model and the processing follow Eqs. (1) to (7) of [Kim et al.](https://arxiv.org/abs/2503.21021). For every beam:

1. The radar sends one frame of 128 chirps of 50 µs (6.4 ms) at 60 GHz with 3.43 GHz of bandwidth, and mixes the echo with the sent chirp.
2. The samples are multiplied with a Hann window, padded with zeros and transformed with a 2D DFT. The result is a map of delay and Doppler.
3. The highest point of the map is found, and the power is averaged over a short stretch of delay around it.

The beam with the highest averaged power wins. Its delay, minus the known delay inside the panel, gives the distance. Its Doppler shift gives the radial speed. The waveform has a range resolution of 4.4 cm and reaches 25.9 m.

The distance is accurate to about a centimetre, so the position error is mostly the distance times the angle error. One degree at 20 m is already 35 cm.

## From one measurement to a track

A full sweep in azimuth and elevation has 2501 beams and takes 16 s. A drone cannot wait that long, so the full sweep is used once, while the drone hovers at the start. After that a loop runs about four times per second:

1. **Predict.** A Kalman filter with a constant-velocity model predicts where the drone will be.
2. **Choose a panel.** Among the panels that cover the predicted place and have a free line of sight, the one with the strongest expected echo is used. The current panel is kept until another one is 3 dB better.
3. **Measure.** The panel sweeps 7 x 5 beams around the predicted direction, which takes 0.224 s. The drone moves meanwhile, so its position is updated for every beam.
4. **Check.** A position that does not fit the prediction (chi-square test, 99.9 %) is rejected.
5. **Update.** The filter combines prediction, position and radial speed.

If no panel can be used, the track continues on the prediction alone. The Unity version can also search with a wider window after an outage. This search is not part of the MATLAB model.

![Path of the drone in the MATLAB warehouse](images/matlab-drone-path.png)

## The Unity simulator

| Scene | Mission |
|---|---|
| City | Delivery along a street of 240 m between buildings of 25 to 60 m. 29 panels on facades and lamp posts, traffic, pedestrians, a crane, rain, and a GNSS receiver with multipath errors for comparison. |
| Building | Inspection of a logistics building of 60 x 40 m with racks, an atrium and an upper floor. 20 panels, forklifts, workers and a door that closes. No GNSS. |

Buildings, shelves and vehicles block the link between panel and drone. Whether a link is free is checked with ray casts for every beam. In the picture, green is the link in use and orange are blocked links.

![Drone in the city scene with free and blocked links](images/unity-camera.jpg)

The dashboard shows the map, the 3D view, the beam powers, the error over time and the state of all panels. Transmit power, panel size, panel errors, filter settings and weather can be changed while the program runs. A second run with other settings can fly beside the first one. Runs can be recorded, replayed and exported as a report.

![Map with panels, coverage and track](images/unity-map-3d.jpg)

### Three ways to compute a measurement

| Engine | What it does | Speed |
|---|---|---|
| `SpectralEngine` | Computes the spectrum only around the peaks, with correctly correlated noise. Default. | Faster than real time |
| `FullDspEngine` | Complete signal chain in C#, sample by sample | Slow, for checks |
| `MatlabSweepEngine` | Sends the request to the MATLAB server | About 0.25 s per window with 16 x 4 panels |

### Code structure

Each layer only uses the ones below it.

| Assembly | Folder in `unity/Assets/RIS` | Task |
|---|---|---|
| `RIS.UI` | `UI` | Dashboard, map, charts, settings, editors |
| `RIS.Scenarios` | `Scenarios` | Generated city and building, missions, moving objects |
| `RIS.Runtime` | `Runtime` | Clock, drone, panels, line of sight, GNSS, export |
| `RIS.Bridge` | `Bridge` | Messages, TCP client, record and replay |
| `RIS.Core` | `Core` | Radar, RIS, signal processing, tracking. Plain C# without Unity, double precision |

The classes in `RIS.Core` name the MATLAB function they correspond to, for example `Tracker` and `tcRunMission.m`.

The simulation uses x east, y north, z up, in metres, as in MATLAB. Unity has y up. `RIS.Runtime.Frames` is the only place where the two are converted. The same seed gives the same flight every time.
