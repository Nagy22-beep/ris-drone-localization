function h = performanceTab(app, tab)
% PERFORMANCETAB  Monte Carlo analyses of the paper's Figs. 6, 7 and 8.
g = uigridlayout(tab, [1 2], 'ColumnWidth', {330, '1x'}, 'Padding', [10 10 10 10]);

rows = {22, 26, 22, 26, 26, 26, 26, 26, 34, 30, '1x'};
left = uigridlayout(g, [numel(rows) 2], 'RowHeight', rows, 'ColumnWidth', {150, '1x'}, 'Padding', [0 0 0 0]);
items = {};
items(end+1, :) = {uilabel(left, 'Text', 'Monte Carlo (paper Figs. 6-8)', 'FontWeight', 'bold', 'FontSize', 13), 1, [1 2]};
h.fig = uidropdown(left, 'Items', {'Fig. 6: transmit power', 'Fig. 7: sweep step', 'Fig. 8: RIS size'}, ...
    'ItemsData', {'fig6', 'fig7', 'fig8'});
items(end+1, :) = {h.fig, 2, [1 2]};
items(end+1, :) = {uilabel(left, 'Text', 'Values of the varied parameter'), 3, [1 2]};
h.values = uieditfield(left, 'text', 'Tooltip', 'Numbers separated by spaces; default: the values of the paper');
items(end+1, :) = {h.values, 4, [1 2]};
h.paperValues = uibutton(left, 'Text', 'Use the paper''s values');
items(end+1, :) = {h.paperValues, 5, [1 2]};
items(end+1, :) = {uilabel(left, 'Text', 'Runs per point'), 6, 1};
h.runs = uispinner(left, 'Limits', [1 5000], 'Step', 10, 'Value', 100, 'RoundFractionalValues', 'on', ...
    'Tooltip', 'Paper: 1000; quick check: 100');
items(end+1, :) = {h.runs, 6, 2};
items(end+1, :) = {uilabel(left, 'Text', 'Base seed'), 7, 1};
h.seed = uispinner(left, 'Limits', [0 1e6], 'Step', 1, 'Value', 2025, 'RoundFractionalValues', 'on', ...
    'Tooltip', 'Run k uses seed base + k (main_paper uses 2025)');
items(end+1, :) = {h.seed, 7, 2};
h.parallel = uicheckbox(left, 'Text', 'Use parallel workers (parfor)', 'Value', true);
items(end+1, :) = {h.parallel, 8, [1 2]};
h.run = uibutton(left, 'Text', 'Run Monte Carlo', 'FontWeight', 'bold', 'FontSize', 13, ...
    'BackgroundColor', [0 0.4470 0.7410], 'FontColor', [1 1 1]);
items(end+1, :) = {h.run, 9, [1 2]};
h.clear = uibutton(left, 'Text', 'Clear the kept runs');
items(end+1, :) = {h.clear, 10, [1 2]};
h.info = uitextarea(left, 'Editable', 'off', 'FontSize', 12);
items(end+1, :) = {h.info, 11, [1 2]};
for i = 1:size(items, 1)
    obj = items{i, 1};
    obj.Layout.Row = items{i, 2};
    obj.Layout.Column = items{i, 3};
end

right = uigridlayout(g, [2 3], 'RowHeight', {'1x', 190}, 'Padding', [0 0 0 0]);
h.ax = gobjects(1, 3);
for k = 1:3
    h.ax(k) = uiaxes(right);
    h.ax(k).Layout.Row = 1; h.ax(k).Layout.Column = k;
end
h.table = uitable(right, 'RowName', {}, 'FontSize', 12, ...
    'ColumnName', {'Value', 'Distance [m]', 'Angle [deg]', 'Position [m]', 'Paper distance', 'Paper angle', 'Paper position'});
h.table.Layout.Row = 2; h.table.Layout.Column = [1 3];

h.values.Value = valuesText(tbPaperCurve('fig6').values);
h.fig.ValueChangedFcn    = @(~, ~) onFigure(app, h);
h.paperValues.ButtonPushedFcn = @(~, ~) onPaperValues(app, h);
h.run.ButtonPushedFcn    = @(~, ~) onRun(app, h);
h.clear.ButtonPushedFcn  = @(~, ~) app.clearMonteCarlo();
h.update = @() update(app, h);
end

function t = valuesText(v)
t = strjoin(arrayfun(@(x) sprintf('%g', x), v, 'UniformOutput', false), ' ');
end

function onFigure(app, h)
h.values.Value = valuesText(tbPaperCurve(h.fig.Value).values);
update(app, h);
end

function onPaperValues(app, h)
h.values.Value = valuesText(tbPaperCurve(h.fig.Value).values);
update(app, h);
end

function onRun(app, h)
v = parseValues(h.values.Value);
if isempty(v) || any(~isfinite(v))
    uialert(app.UIFigure, 'Enter the values as numbers separated by spaces.', 'Invalid values');
    return
end
if strcmp(h.fig.Value, 'fig8') && any(v < 1 | v ~= round(v))
    uialert(app.UIFigure, 'RIS sizes (N_az) must be positive integers.', 'Invalid values');
    return
end
app.runMonteCarlo(h.fig.Value, v, h.runs.Value, h.seed.Value, h.parallel.Value);
end

function update(app, h)
figId = h.fig.Value;
curve = tbPaperCurve(figId);
cl = tbColors();
colors = [cl.orange; cl.purple; cl.green; cl.red; cl.cyan; cl.yellow];
names = {'Distance MAE [m]', 'Angle MAE [deg]', 'Position MAE [m]'};
runs = app.McRuns;
keep = cellfun(@(m) strcmp(m.figId, figId), runs);
runs = runs(keep);

for k = 1:3
    ax = h.ax(k);
    cla(ax); legend(ax, 'off');
    plot(ax, curve.values, curve.mae(:, k), '-s', 'Color', cl.blue, 'LineWidth', 1.6, ...
        'MarkerFaceColor', cl.blue, 'DisplayName', 'Paper (read from the figure)');
    hold(ax, 'on');
    for r = 1:numel(runs)
        m = runs{r};
        n = m.done;
        plot(ax, m.values(1:n), m.mae(1:n, k), '--o', 'Color', colors(1 + mod(r-1, 6), :), 'LineWidth', 1.3, ...
            'DisplayName', sprintf('Run %d: %s, %d runs', r, m.preset, m.numRuns));
    end
    hold(ax, 'off');
    grid(ax, 'on'); box(ax, 'on');
    xlabel(ax, curve.xLabel); ylabel(ax, names{k});
    title(ax, names{k});
    if strcmp(figId, 'fig8')            % log axis, largest RIS on the left as in the paper
        set(ax, 'XScale', 'log', 'XDir', 'reverse', 'XTick', sort(curve.values), ...
            'XTickLabel', arrayfun(@(v) sprintf('4x%d', v), sort(curve.values), 'UniformOutput', false));
    else
        set(ax, 'XScale', 'linear', 'XDir', 'normal', 'XTickMode', 'auto', 'XTickLabelMode', 'auto');
    end
end
legend(h.ax(2), 'Location', 'best');
title(h.ax(1), {curve.title, names{1}});

if isempty(runs)
    h.table.Data = {};
else
    m = runs{end};
    n = m.done;
    data = cell(n, 7);
    for i = 1:n
        data(i, :) = {sprintf('%g', m.values(i)), sprintf('%.4f', m.mae(i, 1)), sprintf('%.2f', m.mae(i, 2)), ...
            sprintf('%.3f', m.mae(i, 3)), num(m.paperMae(i, 1), '%.2f'), num(m.paperMae(i, 2), '%.2f'), num(m.paperMae(i, 3), '%.2f')};
    end
    h.table.Data = data;
end

pNow = app.P;
txt = {sprintf('Base parameters: %s preset (Parameters tab). Only the parameter of the chosen figure changes.', tbPresetName(pNow)), ...
    sprintf('Run k uses seed base + k with the trial function of the paper model, so a run with the settings of main_paper (base seed 2025, 128-point Doppler DFT) reproduces its results.'), ...
    '', ...
    sprintf('Time: roughly 0.2 s per trial with 61 beams on one core; %d points x %d runs = %d trials. The first parallel run also starts the worker pool.', ...
    numel(parseValues(h.values.Value)), h.runs.Value, numel(parseValues(h.values.Value)) * h.runs.Value), ...
    '', ...
    sprintf('Kept runs for this figure: %d (table: the last one).', numel(runs))};
h.info.Value = txt;
end

function v = parseValues(t)
% numbers separated by spaces or commas (no evaluation of the text)
v = sscanf(strrep(t, ',', ' '), '%f').';
end

function s = num(v, fmt)
if isnan(v)
    s = '-';
else
    s = sprintf(fmt, v);
end
end
