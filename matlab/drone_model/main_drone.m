%% Drone model: self-localization of a drone in a warehouse with several RIS panels
% Extends the single-panel setup of the paper to several panels, a moving drone and a Kalman filter.

clear; clc; close all;

%% 1. Run options
model      = 'paper';   % 'paper' (no impairments) or 'calibrated' (assumed hardware impairments)
duration   = 25;        % flight time after the acquisition [s] (one loop of the path takes 23.5 s)
baseSeed   = 2025;      % window k uses seed baseSeed + k
runCompare = true;      % false: main case only
stdRuns    = 20;        % static windows used to set the Kalman measurement noise

scriptDir = fileparts(mfilename('fullpath'));
if isempty(scriptDir), scriptDir = pwd; end
addpath(scriptDir, fullfile(fileparts(scriptDir), 'paper_model'));
resultsDir = fullfile(scriptDir, 'Results', model);
if ~exist(resultsDir, 'dir'), mkdir(resultsDir); end

cases = {'16x16', 'footnote2', 'Main: 16x16, one-way beam'};
if runCompare
    cases(end+1, :) = {'16x4',  'footnote2', 'Paper size: 16x4, one-way beam'};
    cases(end+1, :) = {'16x16', 'eq1',       'Eq. (1) round-trip beam, 16x16'};
end

%% 2. Missions
missions = cell(size(cases, 1), 1);
for c = 1:size(cases, 1)
    scn = tcScenario(cases{c, 1}, model, cases{c, 2});
    scn.duration = duration;
    traj = tcTrajectory(scn);
    fprintf('=== %s (%s model) ===\n', cases{c, 3}, model);
    tic;
    scn.measStd = tcMeasurementStd(scn, stdRuns, baseSeed + 100000);
    fprintf('Kalman measurement std: distance %.2f cm, azimuth %.2f deg, elevation %.2f deg, radial velocity %.2f m/s\n', ...
        100*scn.measStd.d, scn.measStd.psi, scn.measStd.epsl, scn.measStd.v);
    missions{c} = tcRunMission(scn, traj, baseSeed);
    missions{c}.label = cases{c, 3};
    missions{c}.traj = traj;
    s = missions{c}.summary;
    fprintf('%d windows in %.0f s compute. Acquisition error %.2f m.\n', s.cycles, toc, s.acqError);
    fprintf('Position RMSE: raw %.3f m, Kalman %.3f m (MAE %.3f / %.3f m). Handovers %d, rejected %d, window-edge hits %d\n\n', ...
        s.rmseRaw, s.rmseFilt, s.maeRaw, s.maeFilt, s.handovers, s.rejected, s.edgeHits);
end
save(fullfile(resultsDir, 'drone_missions.mat'), 'missions', 'cases', 'model', 'duration', 'baseSeed');

%% 3. Figures of the main case
M = missions{1};
st = M.steps;
xT = [st.xTrue]; xR = [st.xRaw]; xF = [st.xFilt]; tt = [st.tHat];
colors = lines(4);

fig1 = figure('Name', 'Drone model: flight path', 'Position', [80 80 1000 640]);
plot3(M.traj.P(1, :), M.traj.P(2, :), M.traj.P(3, :), '-', 'Color', [0.7 0.7 0.7]); hold on;
plot3(xT(1, :), xT(2, :), xT(3, :), 'k-', 'LineWidth', 1.5);
plot3(xR(1, :), xR(2, :), xR(3, :), '.', 'Color', colors(2, :), 'MarkerSize', 10);
plot3(xF(1, :), xF(2, :), xF(3, :), '-', 'Color', colors(1, :), 'LineWidth', 1.5);
for i = 1:numel(M.scn.panels)
    pp = M.scn.panels(i).pos;
    plot3(pp(1), pp(2), pp(3), 's', 'MarkerSize', 12, 'MarkerFaceColor', colors(4, :), 'MarkerEdgeColor', 'k');
    text(pp(1), pp(2), pp(3) + 0.6, M.scn.panels(i).name, 'HorizontalAlignment', 'center');
end
axis equal; grid on; box on;
xlim([0 M.scn.room(1)]); ylim([0 M.scn.room(2)]); zlim([0 M.scn.room(3)]);
xlabel('x [m]'); ylabel('y [m]'); zlabel('z [m]'); view(-35, 35);
legend({'Path', 'True position', 'Raw estimate, Eq. (7)', 'Kalman track', 'RIS panels'}, 'Location', 'northeastoutside');
title(sprintf('%s: RMSE raw %.2f m, Kalman %.2f m', M.label, M.summary.rmseRaw, M.summary.rmseFilt));

fig2 = figure('Name', 'Drone model: errors', 'Position', [100 100 1000 620]);
subplot(3, 1, 1);
plot(tt, [st.errRaw], '.-', 'Color', colors(2, :)); hold on;
plot(tt, [st.errFilt], '-', 'Color', colors(1, :), 'LineWidth', 1.5);
ylabel('Position error [m]'); grid on; legend('Raw', 'Kalman', 'Location', 'northwest');
title('Position error along the flight');
subplot(3, 1, 2);
plot(tt, xT(3, :), 'k-', 'LineWidth', 1.5); hold on;
plot(tt, xR(3, :), '.', 'Color', colors(2, :));
plot(tt, xF(3, :), '-', 'Color', colors(1, :), 'LineWidth', 1.2);
ylabel('Height z [m]'); grid on; legend('True', 'Raw', 'Kalman', 'Location', 'northwest');
subplot(3, 1, 3);
stairs(tt, [st.active], 'LineWidth', 1.5, 'Color', colors(4, :));
ylim([0.5 numel(M.scn.panels) + 0.5]); yticks(1:numel(M.scn.panels));
ylabel('Active panel'); xlabel('Time [s]'); grid on;

fig3 = figure('Name', 'Drone model: comparison of the cases', 'Position', [120 120 760 420]);
r = cellfun(@(m) [m.summary.rmseRaw, m.summary.rmseFilt], missions, 'UniformOutput', false);
bar(cat(1, r{:}));
set(gca, 'XTickLabel', cellfun(@(m) m.label, missions, 'UniformOutput', false));
ylabel('Position RMSE [m]'); legend('Raw', 'Kalman', 'Location', 'northwest'); grid on;
title(sprintf('Position RMSE over %g s of flight (%s model)', duration, model));

print(fig1, fullfile(resultsDir, 'drone_path.png'), '-dpng', '-r150');
print(fig2, fullfile(resultsDir, 'drone_errors.png'), '-dpng', '-r150');
print(fig3, fullfile(resultsDir, 'drone_comparison.png'), '-dpng', '-r150');
fprintf('Results saved in %s\n', resultsDir);
