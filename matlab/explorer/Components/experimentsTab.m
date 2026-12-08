function h = experimentsTab(app, tab)
% EXPERIMENTSTAB  Paper model versus the assumed hardware impairments at one operating
% point, and the beam patterns that explain the differences.
g = uigridlayout(tab, [1 2], 'ColumnWidth', {330, '1x'}, 'Padding', [10 10 10 10]);

rows = {22, 44, 26, 26, 26, 26, 26, 26, 26, 34, '1x'};
left = uigridlayout(g, [numel(rows) 2], 'RowHeight', rows, 'ColumnWidth', {170, '1x'}, 'Padding', [0 0 0 0]);
items = {};
items(end+1, :) = {uilabel(left, 'Text', 'Hardware-impairment hypotheses', 'FontWeight', 'bold', 'FontSize', 13), 1, [1 2]};
items(end+1, :) = {uilabel(left, 'Text', 'Each selected hypothesis is run alone and all of them together, against the paper model.', ...
    'WordWrap', 'on', 'FontColor', [0.35 0.35 0.35]), 2, [1 2]};
h.h1 = uicheckbox(left, 'Text', 'H1: one-way beam (footnote 2)', 'Value', true);
items(end+1, :) = {h.h1, 3, [1 2]};
h.h2 = uicheckbox(left, 'Text', 'H2: element phase error, std', 'Value', true);
items(end+1, :) = {h.h2, 4, 1};
h.h2deg = uispinner(left, 'Limits', [0 120], 'Step', 5, 'Value', 60, 'ValueDisplayFormat', '%.4g deg');
items(end+1, :) = {h.h2deg, 4, 2};
h.h3 = uicheckbox(left, 'Text', 'H3: pointing error, std', 'Value', true);
items(end+1, :) = {h.h3, 5, 1};
h.h3deg = uispinner(left, 'Limits', [0 10], 'Step', 0.5, 'Value', 2.5, 'ValueDisplayFormat', '%.4g deg');
items(end+1, :) = {h.h3deg, 5, 2};
items(end+1, :) = {uilabel(left, 'Text', 'Runs per configuration'), 6, 1};
h.runs = uispinner(left, 'Limits', [1 5000], 'Step', 10, 'Value', 100, 'RoundFractionalValues', 'on');
items(end+1, :) = {h.runs, 6, 2};
items(end+1, :) = {uilabel(left, 'Text', 'Base seed'), 7, 1};
h.seed = uispinner(left, 'Limits', [0 1e6], 'Step', 1, 'Value', 2025, 'RoundFractionalValues', 'on');
items(end+1, :) = {h.seed, 7, 2};
h.parallel = uicheckbox(left, 'Text', 'Use parallel workers (parfor)', 'Value', true);
items(end+1, :) = {h.parallel, 8, [1 2]};
h.run = uibutton(left, 'Text', 'Run the comparison', 'FontWeight', 'bold', 'FontSize', 13, ...
    'BackgroundColor', [0 0.4470 0.7410], 'FontColor', [1 1 1]);
items(end+1, :) = {h.run, 10, [1 2]};
h.info = uitextarea(left, 'Editable', 'off', 'FontSize', 12);
items(end+1, :) = {h.info, 11, [1 2]};
for i = 1:size(items, 1)
    obj = items{i, 1};
    obj.Layout.Row = items{i, 2};
    obj.Layout.Column = items{i, 3};
end

right = uigridlayout(g, [2 2], 'RowHeight', {'1x', '1x'}, 'Padding', [0 0 0 0]);
h.axBar  = uiaxes(right);
h.axHist = uiaxes(right);
h.axBeam = uiaxes(right);
h.table  = uitable(right, 'RowName', {}, 'FontSize', 12, ...
    'ColumnName', {'Configuration', 'Distance MAE [m]', 'Angle MAE [deg]', 'Position MAE [m]'}, ...
    'ColumnWidth', {'3x', '2x', '2x', '2x'});

h.run.ButtonPushedFcn = @(~, ~) onRun(app, h);
for c = [h.h1 h.h2 h.h3]
    c.ValueChangedFcn = @(~, ~) update(app, h);
end
h.h2deg.ValueChangedFcn = @(~, ~) update(app, h);
h.h3deg.ValueChangedFcn = @(~, ~) update(app, h);
h.update = @() update(app, h);
end

function onRun(app, h)
cfg.h1 = h.h1.Value;
cfg.h2Deg = h.h2deg.Value * h.h2.Value;
cfg.h3Deg = h.h3deg.Value * h.h3.Value;
app.runExperiment(cfg, h.runs.Value, h.seed.Value, h.parallel.Value);
end

function update(app, h)
cl = tbColors();
p = app.P;

% ---- beam patterns (no simulation needed) ----
steer = p.psiTrue + (-30:0.1:30);
sig = h.h2deg.Value * h.h2.Value;
ax = h.axBeam;
cla(ax); legend(ax, 'off');
ref = p.Naz * p.Nel;                                  % |G|^2 of the aligned beam is N^2
plot(ax, steer, 10*log10(tbBeamPattern(p, steer, 'eq1', 0) / ref^2), '-', 'Color', cl.blue, 'LineWidth', 1.5, ...
    'DisplayName', 'Eq. (1), round trip');
hold(ax, 'on');
plot(ax, steer, 10*log10(tbBeamPattern(p, steer, 'footnote2', 0) / ref^2), '--', 'Color', cl.orange, 'LineWidth', 1.5, ...
    'DisplayName', 'Footnote 2, one way (H1)');
if sig > 0
    model = 'eq1';
    if h.h1.Value, model = 'footnote2'; end
    plot(ax, steer, 10*log10(tbBeamPattern(p, steer, model, sig) / ref^2), '-', 'Color', cl.purple, 'LineWidth', 1.5, ...
        'DisplayName', sprintf('%s + phase error %.0f%c (H2, expected)', model, sig, char(176)));
end
xline(ax, p.psiTrue, ':', 'Color', cl.green, 'LineWidth', 1.5, 'HandleVisibility', 'off');
hold(ax, 'off');
ylim(ax, [-35 2]); xlim(ax, steer([1 end]));
grid(ax, 'on'); box(ax, 'on');
xlabel(ax, 'Steering angle \phi_m [deg]'); ylabel(ax, 'E|G_m|^2 / N_{RIS}^2 [dB]');
title(ax, sprintf('Beam power toward the UE, RIS %d x %d', p.Nel, p.Naz));
legend(ax, 'Location', 'south');

% ---- results of the last comparison ----
e = app.ExpResult;
for a = [h.axBar h.axHist]
    cla(a); legend(a, 'off');
end
if isempty(e)
    h.table.Data = {};
    title(h.axBar, 'Angle MAE per configuration: no run yet');
    title(h.axHist, 'Distribution of the angle error: no run yet');
    paperTxt = '';
else
    k = numel(e.names);
    colors = [cl.blue; cl.orange; cl.purple; cl.green; cl.red; cl.cyan];
    b = bar(h.axBar, categorical(e.names, e.names), e.mae(:, 2), 'FaceColor', 'flat');
    b.CData = colors(1 + mod(0:k-1, 6), :);
    hold(h.axBar, 'on');
    if ~isnan(e.paperAngle)
        yline(h.axBar, e.paperAngle, '--', 'Color', cl.red, 'LineWidth', 1.5, ...
            'Label', sprintf('Paper: %.2f%c', e.paperAngle, char(176)));
    end
    hold(h.axBar, 'off');
    ylabel(h.axBar, 'Angle MAE [deg]'); grid(h.axBar, 'on'); box(h.axBar, 'on');
    title(h.axBar, sprintf('Angle MAE at Pt = %g dBm, RIS %d x %d, step %.2f%c (%d runs each)', ...
        e.p.PtdBm, e.p.Nel, e.p.Naz, e.p.sweepStep, char(176), e.numRuns));

    hold(h.axHist, 'on');
    edges = ((-12.5:1:12.5) + 0) * e.p.sweepStep;
    for i = 1:k
        histogram(h.axHist, e.psiErr{i}, edges, 'DisplayStyle', 'stairs', 'LineWidth', 1.5, ...
            'EdgeColor', colors(1 + mod(i-1, 6), :), 'DisplayName', e.names{i});
    end
    hold(h.axHist, 'off');
    xlabel(h.axHist, 'AoD estimate - true AoD [deg]'); ylabel(h.axHist, 'Number of runs');
    title(h.axHist, 'Distribution of the angle error (bins = one sweep step)');
    legend(h.axHist, 'Location', 'northeast'); grid(h.axHist, 'on'); box(h.axHist, 'on');

    data = cell(k, 4);
    for i = 1:k
        data(i, :) = {e.names{i}, sprintf('%.4f', e.mae(i, 1)), sprintf('%.2f', e.mae(i, 2)), sprintf('%.3f', e.mae(i, 3))};
    end
    h.table.Data = data;
    paperTxt = 'No paper value at this Tx power (the paper gives 5, 10, ..., 30 dBm).';
    if ~isnan(e.paperAngle)
        paperTxt = sprintf('Paper (Fig. 6 at %g dBm): angle MAE %.2f deg, position MAE %.2f m.', e.p.PtdBm, e.paperAngle, e.paperPos);
    end
end
h.info.Value = {sprintf(['The operating point is the current parameters (Parameters tab), with the impairments reset to the paper model ' ...
    'for the baseline. Seeds: base + k for run k, the same for every configuration, so the configurations differ only by the hypothesis.']), ...
    '', ...
    'Lower plot: a one-way beam is about twice as wide; random phase errors remove exp(-sigma^2) of the beam power and add a floor in every direction, so neighbouring beams become harder to tell apart in noise.', ...
    '', paperTxt};
end
