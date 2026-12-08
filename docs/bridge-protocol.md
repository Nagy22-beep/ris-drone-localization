# Unity <-> MATLAB bridge, schema version 2

Code: `unity/Assets/RIS/Bridge/Protocol` (`ProtocolCodec`, `CoreJson`) and `matlab/bridge`.
Schema 1 messages (`run_result`, `mc_summary`, written by `tbExport.m` of the explorer) stay valid: they decode as `UnknownMessage` with the raw JSON.

## 1. Framing

- Transport: TCP on localhost (default port **5577**), UTF-8, **one JSON object per line** (NDJSON, `\n` terminated, no line breaks inside a message). The same lines are written to `.ndjson` files for record / replay.
- Every message starts with the envelope `{"type": ..., "schema_version": 2, "id": ...}` followed by the body fields (flat, as schema 1).
- `id`: integer chosen by the requester (> 0); the response carries the same `id`. `0` = no correlation (recordings).
- A receiver rejects `schema_version` > 2; a version below 2 is passed on raw (forward compatible readers ignore unknown fields).

## 2. Conventions

| Item | Rule |
|---|---|
| Frame | Simulation frame of the MATLAB code: x east, y north, **z up**, metres. Unity converts at its own boundary. |
| Keys | `snake_case` with unit suffixes: `_m`, `_s`, `_deg`, `_mps`, `_mps2`, `_hz`, `_db`, `_dbm`, `_dbi`, `_m2`. |
| Vectors | `[x, y, z]`; lists of vectors are arrays of 3-arrays (MATLAB `jsondecode` gives an M x 3 matrix). |
| Indices | **0-based** (`active_index`, `best_index`, `blocked` entries). MATLAB adds 1 on read and subtracts 1 on write. Panels are also identified by `id` (`active_panel_id`, checked against `panels[active_index].id`). |
| Numbers | Doubles written with round-trip precision; integers without a decimal point. Seeds must satisfy \|seed\| <= 2^53; the MATLAB server additionally needs an integer `0 <= seed < 2^32` (`rng(seed)`), otherwise `bad_request`. |
| NaN / Inf | Written as `null` (as MATLAB `jsonencode`), read back as NaN. |
| Beam model | `"footnote2"` (one-way, default) or `"eq1"` (round trip) = MATLAB `p.risModel`. |

## 3. Messages

| Type | Direction | Purpose |
|---|---|---|
| `hello` | Unity -> MATLAB | First message: `client`, `capabilities` (list of types it sends) |
| `hello_ack` | MATLAB -> Unity | `server`, `server_version`, `engines` (e.g. `["tcSweep"]`) |
| `measure_request` | Unity -> MATLAB | One sweep / beam window (arguments of `tcSweep`) |
| `measure_result` | MATLAB -> Unity | Estimates of that sweep (`meas` struct of `tcSweep`) |
| `error` | both | `code`, `message`; `id` = failed request |
| `shutdown` | Unity -> MATLAB | Close the connection / stop the server loop |
| `scenario` | file header | Record / replay: world, panels, loop settings, route |
| `drone_step` | file body | Record / replay: one window of the localization loop |

### 3.1 `measure_request`

| Field | Type | Meaning |
|---|---|---|
| `run_id`, `window_k` | string, int | Run name; window number (0 = acquisition) |
| `seed` | int | Random seed of this sweep (`baseSeed + k`, as `tcRunMission`) |
| `t0_s`, `frame_time_s` | number | Start of frame 0; frame `f` starts at `t0_s + f * frame_time_s` |
| `params` | object | Radar + RIS parameters, see 3.5 |
| `panels` | array | `{id, name, position_m, normal, status}`; `normal` = inward unit normal (panel frame as in `tcPanelFrame`) |
| `active_index`, `active_panel_id` | int | Panel that steers and retransmits |
| `grid` | object | `psi_deg[]`, `eps_deg[]`: one steering direction per frame (M beams) |
| `truth` | object | `t_s[M]`, `position_m[M][3]`, `velocity_mps[M][3]`: true drone state at every frame start |
| `blocked` | array, optional | `blocked[f]` = 0-based indices of panels whose link is blocked during frame `f` (their RIS and body paths are removed) |
| `capture_diagnostics` | bool | Also return the distance profile and the delay-Doppler thumbnail of the best beam |

MATLAB builds `stateFcn(t)` from `truth` (exact sample at a frame time) and calls `tcSweep(p, panels, active+1, grid, t0, frameTime, stateFcn, seed)`.

### 3.2 `measure_result`

| Field | Type | Meaning |
|---|---|---|
| `run_id`, `window_k`, `compute_time_s` | | Echo of the request; server time spent |
| `engine` | string | `tcSweep` (MATLAB), `Spectral` / `FullDsp` (C#) |
| `active_index`, `grid` | | Echo |
| `t_s[M]`, `p_ave[M]`, `tau_s[M]`, `q_bin[M]` | arrays | Per beam: frame start, Eq. (6) power (linear, DFT units), delay of the peak, 0-based Doppler bin |
| `best_index` | int | 0-based best beam |
| `t_hat_s`, `psi_hat_deg`, `eps_hat_deg`, `d_hat_m`, `v_hat_mps`, `x_hat_m` | | Estimates; `x_hat_m` = Eq. (7) in world coordinates |
| `truth` | object | `position_m`, `velocity_mps`, `d_m`, `psi_deg`, `eps_deg`, `vr_mps` at `t_hat_s` |
| `edge`, `blocked_frames` | bool, int | Best beam on the window border; frames with the active link blocked |
| `link_budget` | object | `distance_m`, `ris_path_dbm`, `body_dbm`, `noise_dbm`, `snr_sample_db`, `snr_dft_db`, `gap_db` |
| `snr_dft_measured_db` | number | `p_ave[best] / (noise_w * sum(wN^2) * sum(wK^2))` |
| `diagnostics` | object, optional | `distance_step_m`, `range_profile_db[N_DFT]`, `ddm_rows`, `ddm_cols`, `ddm_db[rows*cols]` (row-major, Doppler centred) |

### 3.3 `scenario` (record header)

`name`, `run_id`, `seed`, `engine`, `params`, `panels`, `config` (3.6), `waypoints[]` (`position_m`, `speed_mps`, `hover_s`, `label`), optional `ramp_time_s` (speed ramp of the route, needed to rebuild the exact flight), optional `room_size_m`.

### 3.4 `drone_step` (record body, one per window)

`run_id`, `k`, `t_start_s`, `t_hat_s`, `t_end_s`, `active_index`, `handover`, `available`, `accepted`, `edge`,
`psi_hat_deg`, `eps_hat_deg`, `d_hat_m`, `v_hat_mps`, `psi_true_deg`, `eps_true_deg`, `d_true_m`, `vr_true_mps`,
`x_true_m`, `v_true_mps`, `x_raw_m` (null entries when unavailable), `x_pred_m`, `x_filt_m`, `v_filt_mps`,
`p_filt[36]` (6 x 6 row-major covariance of [p; v]), `mahal2` (NIS), `nees`, `err_raw_m`, `err_filt_m`, `blocked_frames`,
`snr_dft_db`, optional `search`, `off_beam`, `restarted` (bool, default false, search after a lost track), optional `sweep` (body of a `measure_result`).

### 3.5 `params`

`preset`, `fc_hz`, `bandwidth_hz`, `chirp_s`, `n_samples`, `k_chirps`, `n_dft`, `k_dft`, `k_dft_run`, `pt_dbm`, `gtrx_dbi`,
`rcs_m2`, `zeta_db`, `noise_dbm`, `tau_rb_s`, `delta_s`, `n_az`, `n_el`, `sweep_step_deg`, `beam_model`, `noise_on`,
`elem_phase_err_deg`, `pointing_err_deg`, `weather_loss_db_per_km`.
MATLAB mapping (`paperParameters` field <- key): `fc<-fc_hz`, `B<-bandwidth_hz`, `T<-chirp_s`, `N<-n_samples`, `K<-k_chirps`,
`NDFT<-n_dft`, `KDFT<-k_dft`, `KDFTrun<-k_dft_run`, `PtdBm<-pt_dbm`, `GtrxdBi<-gtrx_dbi`, `RCS<-rcs_m2`, `zetadB<-zeta_db`,
`noisedBm<-noise_dbm`, `tauRB<-tau_rb_s`, `Delta<-delta_s`, `Naz<-n_az`, `Nel<-n_el`, `sweepStep<-sweep_step_deg`,
`risModel<-beam_model`, `noiseOn<-noise_on`, `elemPhaseErrDeg<-elem_phase_err_deg`, `pointingErrDeg<-pointing_err_deg`;
derived fields (`lambda`, `Ts`, `S`, `dElem`) are recomputed. `weather_loss_db_per_km` does not exist in MATLAB: the server rejects a value > 0 with `error` code `unsupported`.

### 3.6 `config`

`limits` (`az_step_deg`, `el_step_deg`, `az_lim_deg`, `el_lim_deg`, `d_min_m`, `d_max_m`, `window_az`, `window_el`),
`handover_db`, `accel_std_mps2`, `use_radial_velocity`, `gate`, `init_vel_std_mps`, `std` (`d_m`, `psi_deg`, `eps_deg`, `v_mps`), `capture_diagnostics`,
optional `recovery` (search after a lost track; missing = off): `enabled`, `cover_sigma`, `coarse_factor`, `max_snr_deficit_db`, `max_rejected`, `restart_vel_std_mps`, `cone_search_after`.

## 4. Session

```
Unity                         MATLAB (risBridgeServer.m)
hello {id:1}            ->
                        <-    hello_ack {id:1, engines:["tcSweep"]}
measure_request {id:2}  ->
                        <-    measure_result {id:2}    (or error {id:2})
...
shutdown                ->    server closes the connection
```

Requests are answered in order; Unity may pipeline at most one acquisition or one window per run (the next window
needs the Kalman update of the previous one). Error codes: `bad_request` (schema violation), `unsupported`, `internal`.

## 5. MATLAB server

`addpath('matlab/bridge'); risBridgeServer()` listens on 127.0.0.1:5577 until Ctrl+C.
`risBridgeServer(5577, struct('once', true))` serves one client and returns. Tests: `matlab/bridge/tests`.

| Limitation of the MATLAB engine | Reply | What Unity does |
|---|---|---|
| `blocked`: only a set of **non-active** panels that stays the same during the window | otherwise `error unsupported` | Uses the C# engine for this window, or treats it as unavailable |
| `weather_loss_db_per_km` > 0 | `error unsupported` | Uses a C# engine |
| `capture_diagnostics` | ignored: no `diagnostics` field | Computes the picture itself |
| `blocked_frames` | always 0 | - |

Timing (16x4 warehouse, R2025b): start sweep with 671 beams about 4.7 s, window with 35 beams about 0.25 s.

## 6. Recordings (`unity/Assets/RIS/Bridge/Recording`)

File `*.ndjson`, UTF-8, `id` 0, in this order:

1. `scenario`: `config.std` = the calibrated std the filter used; `waypoints` + `ramp_time_s` if the drone flew a route.
2. `measure_result` with `window_k` 0: the acquisition (optional).
3. `drone_step` per window with its `sweep`, in time order.

Every line is flushed. A reader skips unknown types, drops an unfinished last line (no line end) and rejects any other defect with the line number.
Replay releases the recorded windows at `t_end_s`, without tracker or engine. The drone flies the route of the header, or (no route) a cubic
Hermite curve through the logged true states. Timeline events of the engine (errors, fallbacks) are not recorded.

## 7. Example (shortened)

```json
{"type":"measure_request","schema_version":2,"id":2,"run_id":"warehouse_16x16_s2025","window_k":1,"seed":2026,"t0_s":0,"frame_time_s":0.0064,"params":{"preset":"paper 16x16 one-way","fc_hz":60000000000,"n_az":16,"n_el":16,"beam_model":"footnote2","...":"..."},"panels":[{"id":1,"name":"RIS 1 (SW)","position_m":[0.3,0.3,4],"normal":[0.7071067811865475,0.7071067811865475,0],"status":"idle"}],"active_index":0,"active_panel_id":1,"grid":{"psi_deg":[-4.5,-4.5],"eps_deg":[-3,-1.5]},"truth":{"t_s":[0,0.0064],"position_m":[[26,10,3.5],[26,10.02,3.5]],"velocity_mps":[[0,3,0.4],[0,3,0.4]]},"capture_diagnostics":false}
```
