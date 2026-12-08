%% Which hardware effects could explain the angle error reported in the paper?
% The paper reports an angle MAE that falls gradually from about 4.2 deg (5 dBm) to 1.85 deg
% (30 dBm) while the distance MAE stays near zero.

clear; clc; close all;

numRuns  = 100;      % runs per point (1000 for smoother curves)
baseSeed = 2025;
PtList   = 5:5:30;
paperAngle = [4.20 3.35 2.95 2.60 2.20 1.85];   % read from Fig. 6
paperPos   = [1.00 0.78 0.68 0.60 0.51 0.46];

thisDir = fileparts(mfilename('fullpath'));
if isempty(thisDir)
    thisDir = pwd;
end
addpath(fullfile(fileparts(thisDir), 'paper_model'));
outDir = fullfile(thisDir, 'Results');
if ~exist(outDir, 'dir')
    mkdir(outDir);
end

%% Hypotheses: {label, risModel, elemPhaseErrDeg, pointingErrDeg}
cases = {
    'Baseline: Eq.(1), noise only',          'eq1',       0,  0
    'H1: footnote-2 beam',                   'footnote2', 0,  0
    'H2: Eq.(1) + 60 deg phase error',       'eq1',       60, 0
    'H1+H2: footnote-2 + 30 deg phase error', 'footnote2', 30, 0
    'H1+H2: footnote-2 + 60 deg phase error', 'footnote2', 60, 0
    'H3: Eq.(1) + 3 deg pointing error',     'eq1',       0,  3
    'H1+H2+H3: 60 deg phase + 2 deg pointing', 'footnote2', 60, 2
    'Calibrated preset (calibratedParameters.m)', 'footnote2', 60, 2.5
    };
numCases = size(cases, 1);

%% Monte Carlo over transmit power
pBase = paperParameters();
pBase.KDFTrun = pBase.K;
psiGrid = -45:pBase.sweepStep:45;

maeAll = zeros(numCases, numel(PtList), 3);
tic;
for c = 1:numCases
    for i = 1:numel(PtList)
        pCase = pBase;
        pCase.risModel        = cases{c, 2};
        pCase.elemPhaseErrDeg = cases{c, 3};
        pCase.pointingErrDeg  = cases{c, 4};
        pCase.PtdBm           = PtList(i);
        maeAll(c, i, :) = monteCarloPoint(pCase, psiGrid, numRuns, baseSeed);
    end
    fprintf('%-42s angle MAE: %s deg | distance MAE max %.3f m (%.0f s)\n', cases{c, 1}, ...
        sprintf('%5.2f ', maeAll(c, :, 2)), max(maeAll(c, :, 1)), toc);
end

%% Distance from the paper curve (RMS over the six power points)
rmsAngle = sqrt(mean((maeAll(:, :, 2) - paperAngle).^2, 2));
rmsPos   = sqrt(mean((maeAll(:, :, 3) - paperPos).^2, 2));
fprintf('\n%-42s %-16s %-16s\n', 'Case', 'RMS angle [deg]', 'RMS pos [m]');
for c = 1:numCases
    fprintf('%-42s %-16.2f %-16.3f\n', cases{c, 1}, rmsAngle(c), rmsPos(c));
end

%% Plot
fig = figure('Name', 'Angle error study', 'Position', [100 100 1100 450]);
subplot(1, 2, 1);
plot(PtList, paperAngle, 'ks-', 'LineWidth', 2, 'MarkerFaceColor', 'k'); hold on;
plot(PtList, squeeze(maeAll(:, :, 2)).', 'o--', 'LineWidth', 1.1);
xlabel('Tx power [dBm]'); ylabel('Angle MAE [deg]');
title('Angle MAE vs Tx power');
legend([{'Paper (Fig. 6)'}; cases(:, 1)], 'Location', 'northeast', 'FontSize', 7);
grid on;

subplot(1, 2, 2);
plot(PtList, paperPos, 'ks-', 'LineWidth', 2, 'MarkerFaceColor', 'k'); hold on;
plot(PtList, squeeze(maeAll(:, :, 3)).', 'o--', 'LineWidth', 1.1);
xlabel('Tx power [dBm]'); ylabel('Position MAE [m]');
title('Position MAE vs Tx power');
grid on;

save(fullfile(outDir, 'angle_error_study.mat'), 'cases', 'PtList', 'maeAll', ...
    'paperAngle', 'paperPos', 'rmsAngle', 'rmsPos', 'numRuns');
print(fig, fullfile(outDir, 'angle_error_study.png'), '-dpng', '-r150');
fprintf('\nSaved in %s\n', outDir);
