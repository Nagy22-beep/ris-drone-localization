%% RIS-Enabled Self-Localization with FMCW Radar - paper model
% Simulation of the setup in Kim et al., arXiv:2503.21021. Independent work, see docs/paper-comparison.md.

clear; clc; close all;

%% 1. Run options
modelPreset   = 'paper'; % 'paper' = paper model only; 'calibrated' = + hardware impairments (see calibratedParameters.m)
runMonteCarlo = true;    % false = only the single-run figures (Figs. 3-5)
numRuns       = 1000;    % Monte Carlo runs per point (paper: 1000). Use 100 for a quick check
kdftMC        = 128;     % Doppler DFT size inside Monte Carlo loops
baseSeed      = 2025;    % random seed policy: run r uses seed baseSeed + r

scriptDir = fileparts(mfilename('fullpath'));
if isempty(scriptDir)
    scriptDir = pwd;
end
addpath(scriptDir);
resultsDir = fullfile(scriptDir, 'Results', modelPreset);
if ~exist(resultsDir, 'dir')
    mkdir(resultsDir);
end

%% 2. Paper parameters (Table I)
% All values are defined once in paperParameters.m (shared with the validation tests and the
% explorer).
p = paperParameters();
if strcmp(modelPreset, 'calibrated')
    p = calibratedParameters(p);   % assumption, NOT in the paper
end

d0 = norm(p.xRIS - p.xUE);       % true UE-RIS distance [m]

%% 3. Simulation configuration display
fprintf('=== RIS-enabled FMCW self-localization, %s parameters ===\n', modelPreset);
fprintf('Carrier %.1f GHz, bandwidth %.4f GHz, chirp %.1f us, slope %.2f MHz/us\n', ...
    p.fc/1e9, p.B/1e9, p.T*1e6, p.S/1e12);
fprintf('N = %d samples, K = %d chirps, fs = %.2f MHz, DFT %d x %d\n', ...
    p.N, p.K, 1/p.Ts/1e6, p.NDFT, p.KDFT);
fprintf('Range resolution c/2B = %.2f cm, distance grid step = %.2f cm\n', ...
    100*p.c/(2*p.B), 100*p.c/(2*p.S*p.Ts*p.NDFT));
fprintf('Max distance = %.2f m, max |velocity| = %.1f m/s\n', ...
    p.c/(2*p.S*p.Ts), p.lambda/(4*p.T));
fprintf('RIS %d x %d (az x el), sweep -45:%.1f:45 deg, Pt = %d dBm\n', ...
    p.Naz, p.Nel, p.sweepStep, p.PtdBm);
fprintf('True distance d0 = %.2f m, true AoD = %.1f deg\n\n', d0, p.psiTrue);

%% 4. Single run with the full paper DFT size (Figs. 3, 4, 5)
psiGrid = -45:p.sweepStep:45;
tic;
res1 = runTrial(p, psiGrid, baseSeed, true);
fprintf('Single run (%.1f s): AoD = %.1f deg, distance = %.3f m, velocity = %.3f m/s\n', ...
    toc, res1.psiHat, res1.dHat, res1.vHat);
fprintf('Estimated UE position = [%.3f, %.3f] m (true [%.1f, %.1f] m)\n\n', ...
    res1.xHat(1), res1.xHat(2), p.xUE(1), p.xUE(2));

% Axes of the delay-Doppler map
tauAxis  = (0:p.NDFT-1)' / (p.S * p.Ts * p.NDFT);    % delay grid [s]
distAxis = tauAxis * p.c / 2;                        % distance axis as plotted in the paper [m]
qSigned  = (0:p.KDFT-1) - p.KDFT * ((0:p.KDFT-1) >= p.KDFT/2);
velAxis  = qSigned / (p.fc * p.T * p.KDFT) * p.c / 2; % velocity axis [m/s]
mapdB    = 10*log10(res1.mapBroadside);

% Two strongest peaks along the zero-velocity cut (RIS beam and RIS body)
profiledB = mapdB(:, 1);
[pkBeam, iBeam] = max(profiledB);
bodyRegion = abs(distAxis - d0) < 0.15;
profileBody = profiledB;
profileBody(~bodyRegion) = -Inf;
[pkBody, iBody] = max(profileBody);
fprintf('Zero-velocity profile: RIS beam peak %.2f m (%.1f dB), RIS body peak %.2f m (%.1f dB), gap %.1f dB\n\n', ...
    distAxis(iBeam), pkBeam, distAxis(iBody), pkBody, pkBeam - pkBody);

% Fig. 3 analog: 2D distance-velocity spectrum at the broadside beam
[~, velOrder] = sort(velAxis);
keepVel  = velOrder(abs(velAxis(velOrder)) <= 20);
keepVel  = keepVel(1:8:end);
keepDist = find(distAxis <= 25);
keepDist = keepDist(1:2:end);
fig3 = figure('Name', 'Fig. 3 (simulated analog)');
surf(distAxis(keepDist), velAxis(keepVel), mapdB(keepDist, keepVel).', 'EdgeColor', 'none');
hold on;
plot3(distAxis(iBeam), 0, pkBeam, 'kv', 'MarkerFaceColor', 'k');
plot3(distAxis(iBody), 0, pkBody, 'kv', 'MarkerFaceColor', 'w');
text(distAxis(iBeam), 0, pkBeam + 5, 'RIS beam');
text(distAxis(iBody), 0, pkBody + 5, 'RIS body');
xlabel('Distance [m]'); ylabel('Velocity [m/s]'); zlabel('|z(\tau,\nu)|^2 [dB]');
title('Simulated 2D distance-velocity spectrum, broadside beam');
colorbar; view(-30, 35); grid on;

% Fig. 4 analog: average power per RIS beam, Eq.(6)
fig4 = figure('Name', 'Fig. 4 (simulated analog)');
PavedB = 10*log10(res1.Pave);
plot(psiGrid, PavedB, 'b.-'); hold on;
plot(res1.psiHat, max(PavedB), 'ro', 'MarkerSize', 12, 'LineWidth', 1.5);
yl = ylim;
plot([p.psiTrue p.psiTrue], yl, 'r-', 'LineWidth', 3);
xlabel('RIS sweep angle \phi^{az}_m [deg]'); ylabel('P_{ave,m} [dB]');
title(sprintf('AoD estimation: estimate %.1f deg (circle), true %.1f deg (bar)', ...
    res1.psiHat, p.psiTrue));
grid on;

% Fig. 5: 1D distance profile at nu ~ 0 (simulation curve only)
fig5 = figure('Name', 'Fig. 5 (simulation curve)');
plot(distAxis, profiledB); hold on;
plot(distAxis(iBeam), pkBeam, 'ko');
plot(distAxis(iBody), pkBody, 'ko');
text(distAxis(iBeam) + 0.5, pkBeam, 'RIS beam');
text(distAxis(iBody) - 4, pkBody, 'RIS body');
xlim([0 26]);
xlabel('Distance [m]'); ylabel('|z(\tau,\nu)|^2 [dB]');
title('1D distance profile at \nu \approx 0, broadside beam');
grid on;

%% 5. Paper values read by eye from Figs. 6-8 (comparison only, not used in the simulation)
% Defined once in paperFigureValues.m (shared with the explorer).
paper = paperFigureValues();

%% 6. Monte Carlo (Figs. 6, 7, 8)
% Note: inside the Monte Carlo loops the Doppler DFT size is K (no zero padding in slow
% time) instead of K_DFT = 4793.
if runMonteCarlo
    pMC = p;
    pMC.KDFTrun = kdftMC;
    fprintf('Monte Carlo with %d runs per point\n', numRuns);

    % Fig. 6: transmit power
    mae6 = zeros(numel(paper.PtList), 3);
    for i = 1:numel(paper.PtList)
        pPoint = pMC;
        pPoint.PtdBm = paper.PtList(i);
        mae6(i, :) = monteCarloPoint(pPoint, -45:pPoint.sweepStep:45, numRuns, baseSeed);
        fprintf('  Fig. 6  Pt = %2d dBm : MAE d = %.3f m, angle = %.2f deg, pos = %.3f m\n', ...
            paper.PtList(i), mae6(i, :));
    end

    % Fig. 7: RIS sweep step
    mae7 = zeros(numel(paper.stepList), 3);
    for i = 1:numel(paper.stepList)
        pPoint = pMC;
        pPoint.sweepStep = paper.stepList(i);
        mae7(i, :) = monteCarloPoint(pPoint, -45:pPoint.sweepStep:45, numRuns, baseSeed);
        fprintf('  Fig. 7  step = %.1f deg : MAE d = %.3f m, angle = %.2f deg, pos = %.3f m\n', ...
            paper.stepList(i), mae7(i, :));
    end

    % Fig. 8: number of RIS elements (4 x Naz)
    mae8 = zeros(numel(paper.NazList), 3);
    for i = 1:numel(paper.NazList)
        pPoint = pMC;
        pPoint.Naz = paper.NazList(i);
        mae8(i, :) = monteCarloPoint(pPoint, -45:pPoint.sweepStep:45, numRuns, baseSeed);
        fprintf('  Fig. 8  RIS 4 x %2d : MAE d = %.3f m, angle = %.2f deg, pos = %.3f m\n', ...
            paper.NazList(i), mae8(i, :));
    end
    save(fullfile(resultsDir, 'paper_montecarlo.mat'), 'mae6', 'mae7', 'mae8', 'numRuns', 'kdftMC', 'paper');
end

%% 6b. Monte Carlo figures (can be re-run alone with "Run Section" after Section 6)
if runMonteCarlo
    fig6 = plotMaeFigure(paper.PtList, mae6, paper.fig6Dist, paper.fig6Angle, paper.fig6Pos, ...
        'Tx power [dBm]', ['MAE vs transmit power (Fig. 6), ' modelPreset ' model']);
    fig7 = plotMaeFigure(paper.stepList, mae7, paper.fig7Dist, paper.fig7Angle, paper.fig7Pos, ...
        'RIS beam sweep resolution [deg]', ['MAE vs sweep resolution (Fig. 7), ' modelPreset ' model']);
    fig8 = plotMaeFigure(1:4, mae8, paper.fig8Dist, paper.fig8Angle, paper.fig8Pos, ...
        'The number of RIS elements', ['MAE vs RIS size (Fig. 8), ' modelPreset ' model']);
    figure(fig8);
    yyaxis left;
    set(gca, 'XTick', 1:4, 'XTickLabel', {'4 X 64', '4 X 16', '4 X 4', '4 X 2'});
end

%% 7. Final results and comparison with the paper
fprintf('\n=== Final results ===\n');
fprintf('Single run: AoD error %.2f deg, distance error %.3f m, position error %.3f m\n', ...
    abs(res1.psiHat - p.psiTrue), abs(res1.dHat - d0), norm(res1.xHat - p.xUE));
fprintf('Beam-to-body peak gap: %.1f dB (paper Fig. 5: about 11 dB)\n', pkBeam - pkBody);

if runMonteCarlo
    fprintf('\nComparison (MATLAB / paper approx.)\n');
    fprintf('%-14s %-18s %-18s %-18s\n', 'Point', 'Distance MAE [m]', 'Angle MAE [deg]', 'Position MAE [m]');
    for i = 1:numel(paper.PtList)
        fprintf('%-14s %6.3f / %-9.2f %6.2f / %-9.2f %6.3f / %-9.2f\n', sprintf('Pt %d dBm', paper.PtList(i)), ...
            mae6(i,1), paper.fig6Dist(i), mae6(i,2), paper.fig6Angle(i), mae6(i,3), paper.fig6Pos(i));
    end
    for i = 1:numel(paper.stepList)
        fprintf('%-14s %6.3f / %-9.2f %6.2f / %-9.2f %6.3f / %-9.2f\n', sprintf('step %.1f', paper.stepList(i)), ...
            mae7(i,1), paper.fig7Dist(i), mae7(i,2), paper.fig7Angle(i), mae7(i,3), paper.fig7Pos(i));
    end
    for i = 1:numel(paper.NazList)
        fprintf('%-14s %6.3f / %-9.2f %6.2f / %-9.2f %6.3f / %-9.2f\n', sprintf('RIS 4x%d', paper.NazList(i)), ...
            mae8(i,1), paper.fig8Dist(i), mae8(i,2), paper.fig8Angle(i), mae8(i,3), paper.fig8Pos(i));
    end
end

% Save numbers and figures
save(fullfile(resultsDir, 'paper_results.mat'), 'p', 'paper', 'res1', 'pkBeam', 'pkBody');
print(fig3, fullfile(resultsDir, 'distance_velocity_map.png'), '-dpng', '-r150');
print(fig4, fullfile(resultsDir, 'beam_power.png'), '-dpng', '-r150');
print(fig5, fullfile(resultsDir, 'distance_profile.png'), '-dpng', '-r150');
if runMonteCarlo
    print(fig6, fullfile(resultsDir, 'error_vs_power.png'), '-dpng', '-r150');
    print(fig7, fullfile(resultsDir, 'error_vs_beam_step.png'), '-dpng', '-r150');
    print(fig8, fullfile(resultsDir, 'error_vs_panel_size.png'), '-dpng', '-r150');
end
fprintf('\nResults saved in %s\n', resultsDir);
