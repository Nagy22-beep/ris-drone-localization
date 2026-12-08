function h = signalsTab(app, tab)
% SIGNALSTAB  Signals of one RIS beam: beat signal, delay-Doppler map, distance profile,
% and the average power of all beams.
g = uigridlayout(tab, [2 1], 'RowHeight', {34, '1x'}, 'Padding', [10 10 10 10]);

top = uigridlayout(g, [1 5], 'ColumnWidth', {200, 100, 150, 150, '1x'}, 'Padding', [0 0 0 0]);
uilabel(top, 'Text', 'Show the RIS beam at angle [deg]', 'FontWeight', 'bold');
h.angle = uispinner(top, 'Limits', [-45 45], 'Step', 1.5, 'ValueDisplayFormat', '%.2f');
uibutton(top, 'Text', 'Show this beam', 'ButtonPushedFcn', @(~, ~) app.setTraceAngle(h.angle.Value));
uibutton(top, 'Text', 'Beam at the true AoD', 'ButtonPushedFcn', @(~, ~) app.setTraceAngle([]));
h.info = uilabel(top, 'Text', '', 'WordWrap', 'on');

grid2 = uigridlayout(g, [2 2], 'Padding', [0 0 0 0]);
h.axBeat = uiaxes(grid2);
h.axMap  = uiaxes(grid2);
h.axProf = uiaxes(grid2);
h.axPave = uiaxes(grid2);

h.update = @() update(app, h);
end

function update(app, h)
axs = [h.axBeat h.axMap h.axProf h.axPave];
for a = axs
    cla(a); legend(a, 'off');
end
if isempty(app.Result)
    h.info.Text = 'No measurement yet: press Run in the Parameters tab.';
    for a = axs, title(a, ''); end
    return
end
res = app.Result;
p   = app.ResultP;
tr  = res.trace;
ax  = tbAxes(p);
cl  = tbColors();
h.angle.Value = max(-45, min(45, tr.psi));
stale = '';
if ~app.isResultCurrent()
    stale = ' (parameters changed since this run)';
end
h.info.Text = sprintf('Beam %d of %d at %.2f%c, |gain| = %.1f of %d. Best beam: %.2f%c%s', ...
    tr.idx, numel(res.psiGrid), tr.psi, char(176), abs(res.beamGain(tr.idx)), p.Naz*p.Nel, ...
    res.psiHat, char(176), stale);

% (a) beat signal of the first chirp, Eq. (1)
n = 0:p.N-1;
plot(h.axBeat, n, real(tr.Y(:, 1)), '-', 'Color', 0.55*cl.blue + 0.45, 'DisplayName', 'Received (with noise), real part');
hold(h.axBeat, 'on');
plot(h.axBeat, n, real(tr.Yclean(:, 1)), '-', 'Color', cl.orange, 'LineWidth', 1.5, 'DisplayName', 'Noise-free part (RIS path + body), real part');
hold(h.axBeat, 'off');
xlim(h.axBeat, [0 p.N-1]);
xlabel(h.axBeat, 'Fast-time sample n'); ylabel(h.axBeat, 'Amplitude [\surdW]');
title(h.axBeat, sprintf('(a) Beat signal Y_m, first chirp (k = 0), Eq. (1): SNR per sample %.1f dB', ...
    10*log10(mean(abs(tr.Yclean(:, 1)).^2) / res.noiseW)));
legend(h.axBeat, 'Location', 'northeast');
grid(h.axBeat, 'on'); box(h.axBeat, 'on');

% (b) delay-Doppler map, Eq. (4)
Z = 10*log10(tr.zPow(:, ax.velOrder) + eps);
imagesc(h.axMap, ax.dist, ax.vel(ax.velOrder), Z.');
set(h.axMap, 'YDir', 'normal');
colormap(h.axMap, parula);
cb = colorbar(h.axMap); cb.Label.String = '|z_m(\tau,\nu)|^2 [dB]';
top = max(Z(:));
clim(h.axMap, [top - 70, top]);
hold(h.axMap, 'on');
plot(h.axMap, ax.dist(tr.pIdx), ax.vel(tr.qIdx), 'o', 'MarkerSize', 10, 'LineWidth', 1.5, 'Color', cl.red);
hold(h.axMap, 'off');
xlim(h.axMap, [0 ax.dist(end)]);
vmax = p.lambda / (4 * p.T);
ylim(h.axMap, [-vmax vmax]);
xlabel(h.axMap, 'Distance \tau c/2 [m]'); ylabel(h.axMap, 'Velocity [m/s]');
title(h.axMap, sprintf('(b) Delay-Doppler map, Eq. (4): peak at %.3f m, %.3f m/s', ...
    ax.dist(tr.pIdx), ax.vel(tr.qIdx)));

% (c) distance profile at the velocity of the peak
prof = 10*log10(tr.zPow(:, tr.qIdx) + eps);
plot(h.axProf, ax.dist, prof, '-', 'Color', cl.blue, 'LineWidth', 0.8, 'DisplayName', 'Profile');
hold(h.axProf, 'on');
[pkB, iB] = max(prof);
plot(h.axProf, ax.dist(iB), pkB, 'o', 'Color', cl.orange, 'MarkerFaceColor', 'w', 'LineWidth', 1.5, ...
    'DisplayName', sprintf('Strongest peak (%.2f m)', ax.dist(iB)));
body = find(abs(ax.dist - res.d0) < 0.15);
ttl = sprintf('(c) Distance profile at %.3f m/s', ax.vel(tr.qIdx));
if ~isempty(body)
    [pkR, j] = max(prof(body));
    iR = body(j);
    plot(h.axProf, ax.dist(iR), pkR, 's', 'Color', cl.red, 'MarkerFaceColor', 'w', 'LineWidth', 1.5, ...
        'DisplayName', sprintf('RIS body region (%.2f m)', ax.dist(iR)));
    ttl = sprintf('%s: peak-to-body gap %.1f dB', ttl, pkB - pkR);
end
hold(h.axProf, 'off');
xlim(h.axProf, [0 ax.dist(end)]);
xlabel(h.axProf, 'Distance \tau c/2 [m]'); ylabel(h.axProf, 'Power [dB]');
title(h.axProf, ttl);
legend(h.axProf, 'Location', 'northeast');
grid(h.axProf, 'on'); box(h.axProf, 'on');

% (d) average power of every beam, Eq. (6)
pv = 10*log10(res.Pave / max(res.Pave));
plot(h.axPave, res.psiGrid, pv, '.-', 'Color', cl.blue, 'MarkerSize', 10, 'DisplayName', 'P_{ave,m}');
hold(h.axPave, 'on');
xline(h.axPave, p.psiTrue, '-', 'Color', cl.green, 'LineWidth', 2, 'DisplayName', 'True AoD');
xline(h.axPave, tr.psi, '--', 'Color', cl.orange, 'LineWidth', 1.5, 'DisplayName', 'Beam shown above');
plot(h.axPave, res.psiHat, 0, 'o', 'Color', cl.red, 'MarkerSize', 9, 'LineWidth', 1.5, 'DisplayName', 'Estimate (best beam)');
hold(h.axPave, 'off');
xlim(h.axPave, [-45 45]);
xlabel(h.axPave, 'RIS sweep angle \phi_m [deg]'); ylabel(h.axPave, 'Normalized P_{ave,m} [dB]');
title(h.axPave, '(d) Average power of each beam, Eq. (6)');
legend(h.axPave, 'Location', 'southwest');
grid(h.axPave, 'on'); box(h.axPave, 'on');
end
