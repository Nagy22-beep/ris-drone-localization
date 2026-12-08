function fig = compare_presets(resultsRoot)
% COMPARE_PRESETS  Position error of both presets next to the values read from the paper.
%   Run main_paper.m with modelPreset = 'paper' and with 'calibrated' first.
%   fig = compare_presets(resultsRoot)   default: the Results folder next to this file
if nargin < 1
    resultsRoot = fullfile(fileparts(mfilename('fullpath')), 'Results');
end
a = load(fullfile(resultsRoot, 'paper', 'paper_montecarlo.mat'));
b = load(fullfile(resultsRoot, 'calibrated', 'paper_montecarlo.mat'));
ref = a.paper;

fig = figure('Name', 'Position error of both presets', 'Position', [80 80 1300 400]);
tiledlayout(fig, 1, 3, 'TileSpacing', 'compact', 'Padding', 'compact');
panel(ref.PtList, a.mae6, b.mae6, ref.fig6Pos, 'Transmit power [dBm]');
ylabel('Mean absolute position error [m]');
panel(ref.stepList, a.mae7, b.mae7, ref.fig7Pos, 'Beam step [deg]');
panel(1:numel(ref.NazList), a.mae8, b.mae8, ref.fig8Pos, 'Panel size');
set(gca, 'XTick', 1:numel(ref.NazList), 'XTickLabel', compose('%d x 4', ref.NazList));
legend({'Published parameters', 'With assumed hardware errors', 'Paper (read from the plots)'}, ...
    'Location', 'northwest');
end

function panel(x, a, b, ref, name)
nexttile;
plot(x, a(:, 3), 'o-', x, b(:, 3), 's-', 'LineWidth', 1.5); hold on;
plot(x, ref, 'x--', 'Color', [0.45 0.45 0.45], 'LineWidth', 1.2, 'MarkerSize', 9);
xlabel(name); grid on;
yl = ylim; ylim([0 yl(2)]);
end
