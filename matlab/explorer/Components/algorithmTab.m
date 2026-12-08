function h = algorithmTab(app, tab)
% ALGORITHMTAB  The processing chain of the paper, one step at a time, drawn from the
% intermediate results of the last run (tbSimulate trace).
g = uigridlayout(tab, [1 2], 'ColumnWidth', {300, '1x'}, 'Padding', [10 10 10 10]);

left = uigridlayout(g, [6 2], 'RowHeight', {22, '1x', 30, 30, 22, 30}, 'Padding', [0 0 0 0]);
steps = stepTitles();
lbl     = uilabel(left, 'Text', 'Processing steps', 'FontWeight', 'bold', 'FontSize', 13);
h.list  = uilistbox(left, 'Items', steps, 'ItemsData', 1:numel(steps), 'Value', 1, 'FontSize', 13);
h.prev  = uibutton(left, 'Text', '< Previous');
h.next  = uibutton(left, 'Text', 'Next >');
h.play  = uibutton(left, 'Text', 'Play the beam sweep', 'UserData', false);
lbl2    = uilabel(left, 'Text', 'Animation delay per beam [s]');
h.delay = uispinner(left, 'Limits', [0 0.5], 'Step', 0.01, 'Value', 0.03, 'ValueDisplayFormat', '%.2f');
place = {lbl, 1, [1 2]; h.list, 2, [1 2]; h.prev, 3, 1; h.next, 3, 2; h.play, 4, [1 2]; lbl2, 5, [1 2]; h.delay, 6, 1};
for i = 1:size(place, 1)
    obj = place{i, 1};
    obj.Layout.Row = place{i, 2};
    obj.Layout.Column = place{i, 3};
end

right = uigridlayout(g, [3 1], 'RowHeight', {70, '1x', 130}, 'Padding', [0 0 0 0]);
h.eq = uilabel(right, 'Text', '', 'Interpreter', 'latex', 'FontSize', 17, 'HorizontalAlignment', 'center');
h.ax = uiaxes(right);
h.text = uitextarea(right, 'Editable', 'off', 'FontSize', 13);

h.list.ValueChangedFcn = @(~, ~) drawStep(app, h);
h.prev.ButtonPushedFcn = @(~, ~) move(app, h, -1);
h.next.ButtonPushedFcn = @(~, ~) move(app, h, +1);
h.play.ButtonPushedFcn = @(~, ~) playSweep(app, h);
h.update = @() drawStep(app, h);
end

function t = stepTitles()
t = {'1. Beat signal, Eq. (1)', '2. Hann window, Eq. (2)', '3. Zero padding, Eq. (3)', ...
     '4. 2D DFT, Eq. (4)', '5. Peak search, Eq. (5)', '6. Average power, Eq. (6)', ...
     '7. Beam sweep and AoD', '8. Distance and velocity', '9. Localization, Eq. (7)'};
end

function move(app, h, d)
h.list.Value = max(1, min(numel(h.list.Items), h.list.Value + d));
drawStep(app, h);
end

function playSweep(app, h)
if h.play.UserData            % a second press stops the animation
    h.play.UserData = false;
    return
end
if isempty(app.Result), return; end
h.list.Value = 7;
drawStep(app, h);
res = app.Result;
cl = tbColors();
pv = 10*log10(res.Pave / max(res.Pave));
h.play.UserData = true;
h.play.Text = 'Stop';
cleanup = onCleanup(@() resetPlay(h));
cla(h.ax);
for m = 1:numel(res.psiGrid)
    if ~isvalid(h.ax) || ~h.play.UserData, break; end
    plot(h.ax, res.psiGrid(1:m), pv(1:m), '.-', 'Color', cl.blue, 'MarkerSize', 10);
    hold(h.ax, 'on');
    [~, best] = max(pv(1:m));
    plot(h.ax, res.psiGrid(m), pv(m), 'o', 'Color', cl.orange, 'MarkerSize', 10, 'LineWidth', 1.5);
    plot(h.ax, res.psiGrid(best), pv(best), 'p', 'Color', cl.red, 'MarkerSize', 14, 'MarkerFaceColor', cl.red);
    hold(h.ax, 'off');
    xlim(h.ax, [-45 45]); ylim(h.ax, [min(pv) - 1, 1]);
    grid(h.ax, 'on'); box(h.ax, 'on');
    xlabel(h.ax, 'RIS sweep angle \phi_m [deg]'); ylabel(h.ax, 'Normalized P_{ave,m} [dB]');
    title(h.ax, sprintf('Beam %d of %d at %.1f%c: best so far %.1f%c', m, numel(res.psiGrid), ...
        res.psiGrid(m), char(176), res.psiGrid(best), char(176)));
    drawnow;
    pause(h.delay.Value);
end
end

function resetPlay(h)
if isvalid(h.play)
    h.play.UserData = false;
    h.play.Text = 'Play the beam sweep';
end
end

function drawStep(app, h)
ax = h.ax;
colorbar(ax, 'off');
cla(ax, 'reset');
if isempty(app.Result)
    h.eq.Text = '';
    h.text.Value = {'No measurement yet: press Run in the Parameters tab.'};
    return
end
res = app.Result;
p   = app.ResultP;
tr  = res.trace;
A   = tbAxes(p);
cl  = tbColors();
i   = h.list.Value;
kMid = 1 + floor(p.K/2);   % a chirp in the middle of the frame (the Hann window is zero at k = 0)
note = '';
if ~app.isResultCurrent()
    note = ' (The parameters changed after this run; press Run to update.)';
end

switch i
    case 1
        h.eq.Text = '$[\mathbf{Y}_m]_{n,k} = \gamma_0 G_m e^{-j2\pi(S\tau_0+f_c\nu_0)nT_s} e^{-j2\pi f_c\nu_0 kT} + \gamma_1 e^{-j2\pi(S\tau_1+f_c\nu_1)nT_s} e^{-j2\pi f_c\nu_1 kT} + w_{n,k,m}$';
        imagesc(ax, 0:p.K-1, 0:p.N-1, real(tr.Yclean));
        set(ax, 'YDir', 'normal'); colormap(ax, parula); colorbar(ax);
        xlabel(ax, 'Chirp index k (slow time)'); ylabel(ax, 'Sample index n (fast time)');
        title(ax, sprintf('Real part of the noise-free beat signal of beam %.2f%c (%d x %d samples)', tr.psi, char(176), p.N, p.K));
        txt = sprintf(['The radar mixes each received chirp with the transmitted one. Every path becomes a tone: its frequency along fast time ' ...
            'is S*tau (distance), its phase rotation along slow time is f_c*nu*T (velocity). The RIS path (gain gamma_0, delay tau_0 = 2d_0/c + tau_RB) is ' ...
            'scaled by the beam gain G_m, here |G_m| = %.1f of %d. The RIS body path (gamma_1) does not depend on the beam. ' ...
            'RIS path power %.1f dBm (aligned), body %.1f dBm, noise %.1f dBm per sample. The plot shows the signal without noise: ' ...
            'with noise the SNR per sample is below 0 dB and the tone is not visible (Signals tab, panel a); it becomes visible after the 2D DFT, ' ...
            'which adds the N*K samples coherently.'], ...
            abs(res.beamGain(tr.idx)), p.Naz*p.Nel, 10*log10(res.pow0*(p.Naz*p.Nel)^2/1e-3), 10*log10(res.pow1/1e-3), p.noisedBm);

    case 2
        h.eq.Text = '$\bar{\mathbf{Y}}_m = \mathbf{w}_N \mathbf{w}_K^{T} \odot \mathbf{Y}_m, \qquad w_A(a) = \sin^2\left(\frac{a\pi}{A}\right)$';
        n = 0:p.N-1;
        plot(ax, n, real(tr.Y(:, kMid)), '-', 'Color', 0.5*cl.blue + 0.5, 'DisplayName', 'Before the window');
        hold(ax, 'on');
        plot(ax, n, real(tr.Yw(:, kMid)) / sin(pi*(kMid-1)/p.K)^2, '-', ...  % undo the slow-time weight
            'Color', cl.blue, 'LineWidth', 1, 'DisplayName', 'After the window');
        env = max(abs(tr.Y(:, kMid)));
        plot(ax, n, env * sin(pi*n/p.N).^2, '--', 'Color', cl.orange, 'LineWidth', 1.5, 'DisplayName', 'Hann window w_N (scaled)');
        hold(ax, 'off');
        legend(ax, 'Location', 'northeast'); xlim(ax, [0 p.N-1]);
        xlabel(ax, 'Fast-time sample n'); ylabel(ax, 'Real part');
        title(ax, sprintf('Chirp k = %d before and after the Hann window', kMid - 1));
        txt = ['A finite record of a tone produces sidelobes around its DFT peak (first sidelobe -13 dB). The Hann window tapers both ends ' ...
            'of the record and lowers the first sidelobe to -31 dB, so the weak RIS-body peak is not hidden by the sidelobes of the RIS-beam peak. ' ...
            'The window is applied in both dimensions (fast time and slow time). Its price is a wider main lobe.'];

    case 3
        h.eq.Text = sprintf('$N \\times K = %d \\times %d \\quad \\rightarrow \\quad N_{DFT} \\times K_{DFT} = %d \\times %d$', ...
            p.N, p.K, p.NDFT, p.KDFTrun);
        x = tr.Yw(:, kMid);
        dN = (0:p.N-1)' / (p.S * p.Ts * p.N) * p.c / 2;
        % Eq. (4) along fast time: z(tau_p) = sum_n x(n) exp(+j 2 pi p n / N_DFT) = N_DFT * ifft(x,
        % N_DFT)
        sN = 20*log10(abs(ifft(x, p.N) * p.N) + eps);
        sP = 20*log10(abs(ifft(x, p.NDFT) * p.NDFT) + eps);
        [~, ipk] = max(sP);
        plot(ax, A.dist, sP, '-', 'Color', cl.blue, 'LineWidth', 1, 'DisplayName', sprintf('%d-point DFT (zero padded)', p.NDFT));
        hold(ax, 'on');
        stem(ax, dN, sN, 'Color', cl.orange, 'Marker', 'o', 'BaseValue', min(sP), 'DisplayName', sprintf('%d-point DFT (no padding)', p.N));
        hold(ax, 'off');
        xlim(ax, A.dist(ipk) + [-0.6 0.6]); ylim(ax, [max(sP) - 60, max(sP) + 5]);
        legend(ax, 'Location', 'northeast');
        xlabel(ax, 'Distance \tau c/2 [m]'); ylabel(ax, 'Magnitude [dB]');
        title(ax, sprintf('Fast-time spectrum of chirp k = %d near the strongest peak', kMid - 1));
        txt = sprintf(['Appending zeros before the DFT evaluates the same spectrum on a finer grid: %.2f cm instead of %.2f cm per bin. ' ...
            'This locates the peak more precisely but does not improve the true resolution c/2B = %.2f cm, which only depends on the bandwidth. ' ...
            'In slow time the run uses %d Doppler points (paper: 4793).'], ...
            100*p.c/(2*p.S*p.Ts*p.NDFT), 100*p.c/(2*p.S*p.Ts*p.N), 100*p.c/(2*p.B), p.KDFTrun);

    case 4
        h.eq.Text = '$z_m(\tau,\nu) = \sum_{k=0}^{K_{DFT}-1}\sum_{n=0}^{N_{DFT}-1} [\mathbf{Y}''_m]_{n,k}\, e^{j2\pi S\tau nT_s}\, e^{j2\pi f_c\nu kT}$';
        Z = 10*log10(tr.zPow(:, A.velOrder) + eps);
        imagesc(ax, A.dist, A.vel(A.velOrder), Z.');
        set(ax, 'YDir', 'normal'); colormap(ax, parula);
        cb = colorbar(ax); cb.Label.String = 'dB';
        clim(ax, [max(Z(:)) - 70, max(Z(:))]);
        xlabel(ax, 'Distance \tau c/2 [m]'); ylabel(ax, 'Velocity [m/s]');
        title(ax, sprintf('Delay-Doppler map of beam %.2f%c', tr.psi, char(176)));
        txt = ['The 2D DFT turns each tone into a peak: its row gives the delay (distance) and its column the Doppler (velocity). ' ...
            'The exponents are positive because the tones in Eq. (1) have negative exponents, so the sum peaks exactly where tau and nu match a path. ' ...
            'With a static UE, both the RIS-beam peak and the RIS-body peak lie at zero velocity.'];

    case 5
        h.eq.Text = '$(\tau_m, \nu_m) = \arg\max_{\tau,\nu} |z_m(\tau,\nu)|^2$';
        prof = 10*log10(tr.zPow(:, tr.qIdx) + eps);
        plot(ax, A.dist, prof, '-', 'Color', cl.blue, 'LineWidth', 0.8, 'DisplayName', 'Profile at \nu_m');
        hold(ax, 'on');
        plot(ax, A.dist(tr.pIdx), prof(tr.pIdx), 'o', 'Color', cl.red, 'MarkerSize', 10, 'LineWidth', 1.5, 'DisplayName', 'Peak (\tau_m, \nu_m)');
        hold(ax, 'off');
        legend(ax, 'Location', 'northeast'); xlim(ax, [0 A.dist(end)]);
        xlabel(ax, 'Distance \tau c/2 [m]'); ylabel(ax, 'Power [dB]');
        title(ax, 'Cut of the map through the strongest point');
        txt = sprintf(['For every beam the strongest point of the map is found. Here it is at distance %.3f m (tau c/2) and velocity %.3f m/s. ' ...
            'When the beam points at the UE this is the RIS-beam peak; when it points elsewhere, the RIS-body reflection may be the strongest, ' ...
            'which is why Eq. (6) and the beam sweep follow.'], A.dist(tr.pIdx), A.vel(tr.qIdx));

    case 6
        h.eq.Text = '$P_{ave,m} = \frac{1}{2\Delta}\int_{\tau_m-\Delta}^{\tau_m+\Delta} |z_m(\tau,\nu_m)|^2\, d\tau$';
        prof = tr.zPow(:, tr.qIdx);
        d = A.dist;
        sel = abs(d - d(tr.pIdx)) < 0.4;
        plot(ax, d(sel), 10*log10(prof(sel)), '.-', 'Color', cl.blue, 'DisplayName', 'Profile at \nu_m');
        hold(ax, 'on');
        win = tr.inWindow;
        plot(ax, d(win), 10*log10(prof(win)), 'o', 'Color', cl.orange, 'MarkerFaceColor', cl.orange, 'DisplayName', 'Samples inside \tau_m \pm \Delta');
        yline(ax, 10*log10(res.Pave(tr.idx)), '--', 'Color', cl.red, 'LineWidth', 1.5, 'DisplayName', 'P_{ave,m} (mean)');
        hold(ax, 'off');
        legend(ax, 'Location', 'southwest');
        xlabel(ax, 'Distance \tau c/2 [m]'); ylabel(ax, 'Power [dB]');
        title(ax, sprintf('Averaging window around the peak of beam %.2f%c', tr.psi, char(176)));
        txt = sprintf(['The power is averaged over a small window of half-width Delta = %.2f ns (%.1f cm in tau c/2) around the peak delay, ' ...
            'which here contains %d DFT samples. Averaging makes the comparison between beams less sensitive to the exact grid position of the peak. ' ...
            'P_ave of this beam: %.1f dB.'], p.Delta*1e9, 100*p.Delta*p.c/2, nnz(win), 10*log10(res.Pave(tr.idx)));

    case 7
        h.eq.Text = '$\hat{m} = \arg\max_m P_{ave,m}, \qquad \hat{\psi} = \phi_{\hat{m}}$';
        pv = 10*log10(res.Pave / max(res.Pave));
        plot(ax, res.psiGrid, pv, '.-', 'Color', cl.blue, 'MarkerSize', 10, 'DisplayName', 'P_{ave,m}');
        hold(ax, 'on');
        xline(ax, p.psiTrue, '-', 'Color', cl.green, 'LineWidth', 2, 'DisplayName', 'True AoD');
        plot(ax, res.psiHat, 0, 'p', 'Color', cl.red, 'MarkerSize', 14, 'MarkerFaceColor', cl.red, 'DisplayName', 'Best beam');
        hold(ax, 'off');
        legend(ax, 'Location', 'southwest'); xlim(ax, [-45 45]);
        xlabel(ax, 'RIS sweep angle \phi_m [deg]'); ylabel(ax, 'Normalized P_{ave,m} [dB]');
        title(ax, sprintf('Beam sweep: %d beams, step %.2f%c', numel(res.psiGrid), p.sweepStep, char(176)));
        txt = sprintf(['Steps 1 to 6 are repeated for every beam of the sweep. The beam with the largest average power points at the UE, ' ...
            'so its angle is the AoD estimate: %.2f%c (true %.2f%c, error %.2f%c). Press "Play the beam sweep" to watch the sweep.'], ...
            res.psiHat, char(176), p.psiTrue, char(176), res.errors.angle, char(176));

    case 8
        h.eq.Text = '$\hat{d} = \frac{(\hat{\tau} - \tau_{RB})\,c}{2}, \qquad \hat{v} = \frac{\hat{\nu}\,c}{2}$';
        tauHat = res.tauM(res.mHat);
        vals = [tauHat*p.c/2, res.dHat, res.d0];
        bh = barh(ax, vals, 0.5, 'FaceColor', 'flat');
        bh.CData = [cl.orange; cl.blue; cl.green];
        set(ax, 'YTick', 1:3, 'YTickLabel', {'Peak position \tau c/2', 'Estimate (minus \tau_{RB}c/2)', 'True distance d_0'});
        xlim(ax, [min(vals) - 0.5, max(vals) + 0.3]);
        for j = 1:3
            text(ax, vals(j) + 0.02, j, sprintf('%.4f m', vals(j)), 'VerticalAlignment', 'middle');
        end
        xlabel(ax, 'Distance [m]');
        title(ax, 'Distance of the best beam');
        txt = sprintf(['The RIS retransmits the chirp after an internal loopback delay tau_RB = %.2f ns, so its peak appears %.3f m behind the RIS. ' ...
            'Removing tau_RB gives the distance estimate %.4f m (true %.4f m, error %.2f mm). ' ...
            'The velocity follows from the Doppler bin of the peak: %.3f m/s (true %.3f m/s, Doppler bin %.4f m/s).'], ...
            p.tauRB*1e9, p.tauRB*p.c/2, res.dHat, res.d0, 1e3*res.errors.distance, res.vHat, p.vUE, p.c/(2*p.fc*p.T*p.KDFTrun));

    case 9
        h.eq.Text = '$\hat{\mathbf{x}}_{UE} = \mathbf{x}_{RIS} + \hat{d}\,[\sin\hat{\psi},\; -\cos\hat{\psi},\; 0]^{T}$';
        drawScene(ax, p, res, res.psiHat);
        txt = sprintf(['Moving from the known RIS position by the estimated distance in the estimated direction gives the UE position ' ...
            '[%.3f, %.3f] m (true [%.3f, %.3f] m, error %.3f m). The angle error dominates: an error of e degrees moves the estimate ' ...
            'sideways by about d_0*e*pi/180 = %.2f m per degree at this distance.'], ...
            res.xHat(1), res.xHat(2), p.xUE(1), p.xUE(2), res.errors.position, res.d0*pi/180);
end
if i ~= 8 && i ~= 9
    grid(ax, 'on');
end
box(ax, 'on');
h.text.Value = {[txt note]};
end
