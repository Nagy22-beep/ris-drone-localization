function tests = test_risBridge
% TEST_RISBRIDGE  The bridge answers a measure_request of Unity with tcSweep.
%   results = runtests('matlab/bridge/tests/test_risBridge.m')
tests = functiontests(localfunctions);
end

function setupOnce(tc)
here = fileparts(mfilename('fullpath'));
addpath(fullfile(here, '..'));
risBridgeSetup();
tc.TestData.fixtures = fullfile(here, 'fixtures');
end

function line = fixture(tc, name)
line = strtrim(fileread(fullfile(tc.TestData.fixtures, name)));
end

function r = handle(line)
[reply, ~, ~] = risBridgeHandle(line);
r = jsondecode(reply);
end

% ---------------------------------------------------------------- handshake
function testHello(tc)
r = handle('{"type":"hello","schema_version":2,"id":1,"client":"RIS_Drone_Unity","capabilities":["measure_request"]}');
verifyEqual(tc, r.type, 'hello_ack');
verifyEqual(tc, r.id, 1);
verifyTrue(tc, any(strcmp(cellstr(r.engines), 'tcSweep')));
end

function testShutdown(tc)
[reply, stop] = risBridgeHandle('{"type":"shutdown","schema_version":2,"id":0}');
verifyEmpty(tc, reply);
verifyTrue(tc, stop);
end

% ---------------------------------------------------------------- measurement
function testWarehouseEqualsDirectTcSweep(tc)
% The decoded Unity request must give exactly what the drone model computes for the same
% scenario.
line = fixture(tc, 'measure_request_warehouse.json');
msg = jsondecode(line);
r = handle(line);
verifyEqual(tc, r.type, 'measure_result');
verifyEqual(tc, r.id, 2);
verifyEqual(tc, r.window_k, 15);
verifyEqual(tc, r.engine, 'tcSweep');

% independent setup: tcScenario panels and parameters, tcTrajectory truth
scn = tcScenario('16x16', 'paper', 'footnote2');
traj = tcTrajectory(scn);
p = risParamsFromJson(msg.params);
for f = {'fc', 'B', 'T', 'N', 'K', 'NDFT', 'KDFTrun', 'PtdBm', 'zetadB', 'noisedBm', 'tauRB', 'Delta', 'Naz', 'Nel', 'lambda', 'S', 'Ts'}
    verifyEqual(tc, p.(f{1}), scn.p.(f{1}), 'RelTol', 1e-12, f{1});
end
verifyEqual(tc, p.risModel, scn.p.risModel);
panels = risPanelsFromJson(msg.panels);
for i = 1:4
    verifyEqual(tc, panels(i).pos, scn.panels(i).pos, 'AbsTol', 1e-12);
    verifyEqual(tc, panels(i).R, scn.panels(i).R, 'AbsTol', 1e-12);
end
% C# figure-eight == tcTrajectory at every frame time
for k = 1:numel(msg.truth.t_s)
    [x, v] = traj.stateFcn(msg.truth.t_s(k));
    verifyEqual(tc, msg.truth.position_m(k, :).', x, 'AbsTol', 1e-6);
    verifyEqual(tc, msg.truth.velocity_mps(k, :).', v, 'AbsTol', 1e-3);
end

grid = [msg.grid.psi_deg(:), msg.grid.eps_deg(:)];
direct = tcSweep(scn.p, scn.panels, msg.active_index + 1, grid, msg.t0_s, msg.frame_time_s, traj.stateFcn, msg.seed);
verifyEqual(tc, r.best_index + 1, direct.mBest);
verifyEqual(tc, r.psi_hat_deg, direct.psiHat);
verifyEqual(tc, r.eps_hat_deg, direct.epslHat);
verifyEqual(tc, r.d_hat_m, direct.dHat, 'AbsTol', 1e-9);
verifyEqual(tc, r.p_ave(:), direct.Pave(:), 'RelTol', 1e-6);
verifyEqual(tc, r.x_hat_m(:), direct.xHat(:), 'AbsTol', 1e-6);
verifyEqual(tc, numel(r.t_s), size(grid, 1));
verifyGreaterThan(tc, r.snr_dft_measured_db, 20);
end

function testAgreesWithUnitySpectralEngine(tc)
% Different random streams: same beam within one step, same distance within 3 cm.
r = handle(fixture(tc, 'measure_request_warehouse.json'));
u = jsondecode(fixture(tc, 'measure_result_warehouse_spectral.json'));
verifyLessThanOrEqual(tc, abs(r.psi_hat_deg - u.psi_hat_deg), 1.5 + 1e-9);
verifyLessThanOrEqual(tc, abs(r.eps_hat_deg - u.eps_hat_deg), 1.5 + 1e-9);
verifyLessThan(tc, abs(r.d_hat_m - u.d_hat_m), 0.03);
verifyEqual(tc, r.link_budget.snr_dft_db, u.link_budget.snr_dft_db, 'AbsTol', 0.5);
verifyEqual(tc, r.truth.d_m, u.truth.d_m, 'AbsTol', 1e-6);
end

function testSingleBeamPaperGeometry(tc)
% 1-element arrays (scalars after jsondecode / jsonencode) and the paper geometry (the paper
% model case).
r = handle(fixture(tc, 'measure_request_paper_1beam.json'));
verifyEqual(tc, r.type, 'measure_result');
verifyEqual(tc, r.best_index, 0);
verifyTrue(tc, isscalar(r.p_ave));
verifyEqual(tc, r.d_hat_m, 13.38, 'AbsTol', 0.03);
verifyEqual(tc, r.link_budget.ris_path_dbm, -74.7, 'AbsTol', 0.1);
verifyEqual(tc, r.link_budget.gap_db, 11.85, 'AbsTol', 0.05);
end

% ---------------------------------------------------------------- blockage
function testBlockedNonActivePanelIsRemoved(tc)
msg = jsondecode(fixture(tc, 'measure_request_warehouse.json'));
M = numel(msg.grid.psi_deg);
msg.blocked = repmat({2}, M, 1);                 % panel index 2 blocked in every frame
r = handle(jsonencode(msg));
verifyEqual(tc, r.type, 'measure_result');
verifyEqual(tc, r.active_index, 0);
end

function testBlockedActiveOrChangingIsUnsupported(tc)
msg = jsondecode(fixture(tc, 'measure_request_warehouse.json'));
M = numel(msg.grid.psi_deg);
a = msg; a.blocked = repmat({0}, M, 1);
r = handle(jsonencode(a));
verifyEqual(tc, r.code, 'unsupported');
b = msg; b.blocked = [repmat({zeros(1, 0)}, M - 1, 1); {3}];
r = handle(jsonencode(b));
verifyEqual(tc, r.code, 'unsupported');
end

% ---------------------------------------------------------------- errors
function testErrors(tc)
r = handle('not json');
verifyEqual(tc, r.code, 'bad_request');
verifyEqual(tc, r.id, 0);
r = handle('{"type":"measure_request","schema_version":2,"id":42}');
verifyEqual(tc, r.code, 'bad_request');
verifyEqual(tc, r.id, 42);
r = handle('{"type":"hello","schema_version":3,"id":5}');
verifyEqual(tc, r.code, 'bad_request');
r = handle('{"type":"drone_step","schema_version":2,"id":6}');
verifyEqual(tc, r.code, 'unsupported');

msg = jsondecode(fixture(tc, 'measure_request_warehouse.json'));
w = msg; w.params.weather_loss_db_per_km = 15;
verifyEqual(tc, getfield(handle(jsonencode(w)), 'code'), 'unsupported'); % #ok<GFLD>
s = msg; s.seed = 2^33;
verifyEqual(tc, getfield(handle(jsonencode(s)), 'code'), 'bad_request'); % #ok<GFLD>
q = msg; q.active_panel_id = 99;
verifyEqual(tc, getfield(handle(jsonencode(q)), 'code'), 'bad_request'); % #ok<GFLD>
end
