function h = exportTab(app, tab)
% EXPORTTAB  Save results (MAT, CSV, JSON for the MATLAB-to-Unity bridge) and plots
% (PNG).
g = uigridlayout(tab, [8 3], 'RowHeight', {22, 30, 22, 34, 34, 34, 22, '1x'}, ...
    'ColumnWidth', {320, 120, '1x'}, 'Padding', [10 10 10 10]);
items = {};
items(end+1, :) = {uilabel(g, 'Text', 'Export folder', 'FontWeight', 'bold', 'FontSize', 13), 1, [1 3]};
h.folder = uieditfield(g, 'text', 'Value', fullfile(app.RootDir, 'Exports'));
items(end+1, :) = {h.folder, 2, [1 2]};
h.browse = uibutton(g, 'Text', 'Browse ...');
items(end+1, :) = {h.browse, 2, 3};
items(end+1, :) = {uilabel(g, 'Text', 'What to export', 'FontWeight', 'bold', 'FontSize', 13), 3, [1 3]};
h.run = uibutton(g, 'Text', 'Last measurement (MAT, CSV, JSON)');
items(end+1, :) = {h.run, 4, 1};
items(end+1, :) = {uilabel(g, 'Text', 'run_result message; per-beam powers; distance profile of the shown beam', ...
    'FontColor', [0.35 0.35 0.35]), 4, [2 3]};
h.mc = uibutton(g, 'Text', 'Monte Carlo runs (MAT, CSV, JSON)');
items(end+1, :) = {h.mc, 5, 1};
items(end+1, :) = {uilabel(g, 'Text', 'every kept run of the Performance tab; one mc_summary message per point', ...
    'FontColor', [0.35 0.35 0.35]), 5, [2 3]};
h.figs = uibutton(g, 'Text', 'All plots of all tabs (PNG, 200 dpi)');
items(end+1, :) = {h.figs, 6, 1};
items(end+1, :) = {uilabel(g, 'Text', 'every plot that currently shows data', 'FontColor', [0.35 0.35 0.35]), 6, [2 3]};
items(end+1, :) = {uilabel(g, 'Text', 'Written files', 'FontWeight', 'bold', 'FontSize', 13), 7, [1 3]};
h.log = uitextarea(g, 'Editable', 'off', 'FontName', 'Consolas', 'FontSize', 12, 'Value', { ...
    'JSON files follow the MATLAB-to-Unity bridge contract, schema_version 1 (paper frame, SI units, angles in degrees).', ...
    'Powers in dBm are the echo power per ADC sample that a DFT peak corresponds to (|z|^2 divided by the window and DFT gain).', ''});
items(end+1, :) = {h.log, 8, [1 3]};
for i = 1:size(items, 1)
    obj = items{i, 1};
    obj.Layout.Row = items{i, 2};
    obj.Layout.Column = items{i, 3};
end

h.browse.ButtonPushedFcn = @(~, ~) onBrowse(app, h);
h.run.ButtonPushedFcn  = @(~, ~) onExport(app, h, 'run');
h.mc.ButtonPushedFcn   = @(~, ~) onExport(app, h, 'mc');
h.figs.ButtonPushedFcn = @(~, ~) onExport(app, h, 'figs');
h.update = @() update(app, h);
end

function onBrowse(app, h)
start = h.folder.Value;
if ~exist(start, 'dir'), start = app.RootDir; end
d = uigetdir(start, 'Export folder');
figure(app.UIFigure);                 % bring the app back to the front
if ischar(d)
    h.folder.Value = d;
end
end

function onExport(app, h, kind)
try
    files = app.exportResults(kind, h.folder.Value);
    if isempty(files)
        msg = {sprintf('[%s] Nothing to export for "%s".', char(datetime('now', 'Format', 'HH:mm:ss')), kind)};
    else
        msg = [{sprintf('[%s] %d file(s):', char(datetime('now', 'Format', 'HH:mm:ss')), numel(files))}, ...
            cellfun(@(f) ['  ' f], files, 'UniformOutput', false)];
    end
catch err
    msg = {sprintf('Export failed: %s', err.message)};
end
h.log.Value = [h.log.Value(:); msg(:)];
scroll(h.log, 'bottom');
end

function update(app, h)
h.run.Enable = ~isempty(app.Result);
h.mc.Enable  = ~isempty(app.McRuns);
end
