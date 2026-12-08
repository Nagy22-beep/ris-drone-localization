function h = parametersTab(app, tab)
% PARAMETERSTAB  Controls for every editable parameter, presets, and Run.
spec = tbParamSpec();
g = uigridlayout(tab, [1 2], 'ColumnWidth', {560, '1x'}, 'Padding', [10 10 10 10]);

% ---------------- left: controls ----------------
groups = unique({spec.group}, 'stable');
nRows = 2 + numel(groups) + numel(spec) + 6;
c = uigridlayout(g, [nRows 3], 'ColumnWidth', {190, 110, '1x'}, ...
    'RowHeight', repmat({26}, 1, nRows), 'RowSpacing', 4, 'Scrollable', 'on');
row = 0;

row = row + 1;
lbl = uilabel(c, 'Text', 'Presets', 'FontWeight', 'bold', 'FontSize', 13);
lbl.Layout.Row = row; lbl.Layout.Column = 1;
row = row + 1;
b1 = uibutton(c, 'Text', 'Paper model', 'Tooltip', 'Table I of the paper, Eq. (1) beam, no impairments', ...
    'ButtonPushedFcn', @(~, ~) app.applyPreset('paper'));
b1.Layout.Row = row; b1.Layout.Column = 1;
b2 = uibutton(c, 'Text', 'Calibrated model', 'Tooltip', 'Paper model + one-way beam, 60 deg phase errors, 2.5 deg pointing error (assumptions)', ...
    'ButtonPushedFcn', @(~, ~) app.applyPreset('calibrated'));
b2.Layout.Row = row; b2.Layout.Column = 2;
h.presetLabel = uilabel(c, 'Text', '');
h.presetLabel.Layout.Row = row; h.presetLabel.Layout.Column = 3;

h.spin = struct();
for gi = 1:numel(groups)
    row = row + 1;
    lbl = uilabel(c, 'Text', groups{gi}, 'FontWeight', 'bold', 'FontSize', 13);
    lbl.Layout.Row = row; lbl.Layout.Column = [1 3];
    for s = spec(strcmp({spec.group}, groups{gi}))
        row = row + 1;
        lbl = uilabel(c, 'Text', s.label);
        lbl.Layout.Row = row; lbl.Layout.Column = 1;
        sp = uispinner(c, 'Limits', [s.min s.max], 'Step', s.step, ...
            'ValueDisplayFormat', '%.6g', 'Tooltip', s.note, ...
            'ValueChangedFcn', @(~, e) app.setParam(s.field, e.Value / s.scale));
        if s.integer
            sp.RoundFractionalValues = 'on';
        end
        sp.Layout.Row = row; sp.Layout.Column = 2;
        note = uilabel(c, 'Text', [s.unit '   ' s.note], 'FontColor', [0.35 0.35 0.35]);
        note.Layout.Row = row; note.Layout.Column = 3;
        h.spin.(s.field) = struct('ctrl', sp, 'scale', s.scale);
    end
end

row = row + 1;
lbl = uilabel(c, 'Text', 'Model and run options', 'FontWeight', 'bold', 'FontSize', 13);
lbl.Layout.Row = row; lbl.Layout.Column = [1 3];

row = row + 1;
lbl = uilabel(c, 'Text', 'RIS beam model');
lbl.Layout.Row = row; lbl.Layout.Column = 1;
h.model = uidropdown(c, 'Items', {'Eq. (1): round-trip beam (paper)', 'Footnote 2: one-way beam'}, ...
    'ItemsData', {'eq1', 'footnote2'}, 'ValueChangedFcn', @(~, e) app.setParam('risModel', e.Value));
h.model.Layout.Row = row; h.model.Layout.Column = [2 3];

row = row + 1;
h.noise = uicheckbox(c, 'Text', 'Add thermal noise (switch off only to study the noiseless model)', ...
    'ValueChangedFcn', @(~, e) app.setParam('noiseOn', e.Value));
h.noise.Layout.Row = row; h.noise.Layout.Column = [1 3];

row = row + 1;
lbl = uilabel(c, 'Text', 'Doppler DFT size of a run');
lbl.Layout.Row = row; lbl.Layout.Column = 1;
h.kdft = uidropdown(c, 'Items', {'Fast: 128 points (same estimates)', 'Paper: 4793 points (slow, fine Doppler axis)'}, ...
    'ItemsData', {128, 4793}, 'ValueChangedFcn', @(~, e) app.setParam('KDFTrun', e.Value));
h.kdft.Layout.Row = row; h.kdft.Layout.Column = [2 3];

row = row + 1;
lbl = uilabel(c, 'Text', 'Random seed of the run');
lbl.Layout.Row = row; lbl.Layout.Column = 1;
h.seed = uispinner(c, 'Limits', [0 1e6], 'Step', 1, 'RoundFractionalValues', 'on', ...
    'ValueDisplayFormat', '%.0f', 'Tooltip', 'Same seed and parameters = same result (same seed policy as main_paper)', ...
    'ValueChangedFcn', @(~, e) app.setSeed(e.Value));
h.seed.Layout.Row = row; h.seed.Layout.Column = 2;

row = row + 1;
h.run = uibutton(c, 'Text', 'Run measurement', 'FontWeight', 'bold', 'FontSize', 13, ...
    'BackgroundColor', [0 0.4470 0.7410], 'FontColor', [1 1 1], ...
    'ButtonPushedFcn', @(~, ~) app.runSingle());
h.run.Layout.Row = row; h.run.Layout.Column = [1 2];

% ---------------- right: results ----------------
r = uigridlayout(g, [4 1], 'RowHeight', {22, 150, '1x', 50}, 'Padding', [0 0 0 0]);
uilabel(r, 'Text', 'Last measurement', 'FontWeight', 'bold', 'FontSize', 13);
h.results = uitable(r, 'ColumnName', {'Quantity', 'Estimate', 'True', 'Error'}, 'RowName', {}, ...
    'ColumnWidth', {'4x', '3x', '3x', '3x'}, 'FontSize', 12);
h.ax = uiaxes(r);
h.status = uilabel(r, 'Text', '', 'WordWrap', 'on', 'FontColor', [0.6 0.1 0.1]);

h.update = @() update(app, h);
end

function update(app, h)
p = app.P;
names = fieldnames(h.spin);
for i = 1:numel(names)
    s = h.spin.(names{i});
    s.ctrl.Value = tbGet(p, names{i}) * s.scale;
end
h.model.Value = p.risModel;
h.noise.Value = p.noiseOn;
h.kdft.Value = p.KDFTrun;
h.seed.Value = app.Seed;
h.presetLabel.Text = ['Current: ' tbPresetName(p)];

[~, geo] = tbGeometry(p);
cl = tbColors();
cla(h.ax);
if isempty(app.Result)
    h.results.Data = {};
    title(h.ax, 'Average power per beam, Eq. (6): no run yet');
else
    res = app.Result;
    pr = app.ResultP;
    h.results.Data = {
        'AoD [deg]',            sprintf('%.2f', res.psiHat), sprintf('%.2f', pr.psiTrue), sprintf('%.2f', res.errors.angle)
        'Distance [m]',         sprintf('%.4f', res.dHat),   sprintf('%.4f', res.d0),     sprintf('%.4f', res.errors.distance)
        'Velocity [m/s]',       sprintf('%.3f', res.vHat),   sprintf('%.3f', pr.vUE),     sprintf('%.3f', abs(res.vHat - pr.vUE))
        'Position x [m]',       sprintf('%.3f', res.xHat(1)), sprintf('%.3f', pr.xUE(1)), ''
        'Position y [m]',       sprintf('%.3f', res.xHat(2)), sprintf('%.3f', pr.xUE(2)), sprintf('%.3f (norm)', res.errors.position)};
    pv = 10*log10(res.Pave / max(res.Pave));
    plot(h.ax, res.psiGrid, pv, '.-', 'Color', cl.blue, 'MarkerSize', 10, 'DisplayName', 'P_{ave,m}');
    hold(h.ax, 'on');
    xline(h.ax, pr.psiTrue, '-', 'Color', cl.green, 'LineWidth', 2, 'DisplayName', 'True AoD');
    plot(h.ax, res.psiHat, 0, 'o', 'Color', cl.orange, 'MarkerSize', 9, 'LineWidth', 1.5, 'DisplayName', 'Estimate');
    hold(h.ax, 'off');
    legend(h.ax, 'Location', 'southwest');
    title(h.ax, sprintf('Average power per beam, Eq. (6) (seed %d)', app.ResultSeed));
end
xlabel(h.ax, 'RIS sweep angle \phi_m [deg]'); ylabel(h.ax, 'Normalized P_{ave,m} [dB]');
grid(h.ax, 'on'); box(h.ax, 'on'); xlim(h.ax, [-45 45]);

msg = strjoin(geo.warnings, ' ');
if ~isempty(app.Result) && ~app.isResultCurrent()
    msg = strtrim([msg ' Results are out of date: press Run measurement.']);
end
if p.KDFTrun > 128
    msg = strtrim([msg sprintf(' Paper Doppler DFT: one run takes about %d s.', round(0.15*numel(-45:p.sweepStep:45)))]);
end
h.status.Text = msg;
end
