function h = overviewTab(app, tab)
% OVERVIEWTAB  The scene, what the application does, and the key numbers.
g = uigridlayout(tab, [1 2], 'ColumnWidth', {'5x', '4x'}, 'Padding', [10 10 10 10]);

h.ax = uiaxes(g);

r = uigridlayout(g, [5 1], 'RowHeight', {30, 150, 22, '1x', 40}, 'Padding', [0 0 0 0]);
uilabel(r, 'Text', 'RIS-Enabled Self-Localization with FMCW Radar', 'FontSize', 17, 'FontWeight', 'bold');
uitextarea(r, 'Editable', 'off', 'FontSize', 12, 'Value', { ...
    'Reproduction of H. Kim et al., "RIS-Enabled Self-Localization with FMCW Radar", arXiv:2503.21021, 2025.', ...
    '', ...
    'An FMCW radar (the UE) finds its own position with the help of a reconfigurable intelligent surface (RIS) at a known place. The RIS sweeps its beam; for every beam the radar measures the delay-Doppler map of the echo. The beam with the strongest echo gives the angle, the delay gives the distance, and Eq. (7) gives the position.', ...
    '', ...
    'How to use: 1) set the parameters or choose a preset (Parameters tab); 2) press Run; 3) inspect the signals of any beam (Signals tab) and follow the processing chain step by step (Algorithm tab). Every run uses the same equations and random-number policy as main_paper.'});
uilabel(r, 'Text', 'Key quantities (update when a parameter changes)', 'FontWeight', 'bold');
h.table = uitable(r, 'ColumnName', {'Quantity', 'Value'}, 'RowName', {}, ...
    'ColumnWidth', {'2x', '1x'}, 'FontSize', 12);
h.status = uilabel(r, 'Text', '', 'WordWrap', 'on', 'FontColor', [0.6 0.1 0.1]);

h.update = @() update(app, h);
end

function update(app, h)
p = app.P;
[~, geo] = tbGeometry(p);
b = tbLinkBudget(p);
res = [];
if app.isResultCurrent()
    res = app.Result;
end
beam = [];
if ~isempty(res)
    beam = res.psiHat;
end
drawScene(h.ax, p, res, beam);

rows = {
    'Preset',                                  tbPresetName(p)
    'RIS size (elevation x azimuth)',          sprintf('%d x %d = %d elements', p.Nel, p.Naz, b.nRIS)
    'True distance d_0',                       sprintf('%.2f m', geo.d0)
    'True AoD (from RIS broadside)',           sprintf('%.2f deg', p.psiTrue)
    'Range resolution c/2B',                   sprintf('%.2f cm', 100*b.rangeRes_m)
    'Distance grid step (zero-padded DFT)',    sprintf('%.2f cm', 100*b.distGrid_m)
    'Largest distance on the DFT axis',        sprintf('%.2f m', b.dmax_m)
    'Largest unambiguous velocity',            sprintf('%.1f m/s', b.vmax_ms)
    'Doppler bin of a run',                    sprintf('%.4f m/s (Doppler DFT %d)', b.dopplerBin_ms, p.KDFTrun)
    'RIS path power (aligned beam)',           sprintf('%.1f dBm', b.ris_dBm)
    'RIS body power',                          sprintf('%.1f dBm', b.body_dBm)
    'Beam-to-body gap',             sprintf('%.2f dB', b.gap_dB)
    'SNR per sample / after 2D DFT',           sprintf('%.1f / %.1f dB', b.snrSample_dB, b.snrDFT_dB)
    'Beams per sweep',                         sprintf('%d', b.numBeams)};
if ~isempty(res)
    rows = [rows; {
        'Last run: AoD estimate',              sprintf('%.2f deg (error %.2f deg)', res.psiHat, res.errors.angle)
        'Last run: distance estimate',         sprintf('%.4f m (error %.2f mm)', res.dHat, 1e3*res.errors.distance)
        'Last run: velocity estimate',         sprintf('%.3f m/s (true %.3f m/s)', res.vHat, p.vUE)
        'Last run: position estimate',         sprintf('[%.3f, %.3f] m (error %.3f m)', res.xHat(1), res.xHat(2), res.errors.position)}];
end
h.table.Data = rows;

msg = strjoin(geo.warnings, ' ');
if isempty(app.Result)
    msg = strtrim([msg ' No measurement yet: press Run in the Parameters tab.']);
elseif ~app.isResultCurrent()
    msg = strtrim([msg ' The parameters changed after the last run: press Run to update the results.']);
end
h.status.Text = msg;
end
