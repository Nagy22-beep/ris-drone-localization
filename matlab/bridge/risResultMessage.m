function r = risResultMessage(msg, meas, ctx, computeTime)
% RISRESULTMESSAGE  tcSweep meas struct -> measure_result message (docs/bridge-protocol.md
% 3.2).
p = ctx.p;
r = struct('type', 'measure_result', 'schema_version', 2, 'id', field(msg, 'id', 0));
r.run_id = field(msg, 'run_id', '');
r.window_k = field(msg, 'window_k', 0);
r.compute_time_s = computeTime;
r.engine = 'tcSweep';
r.active_index = ctx.active - 1;
r.grid = struct('psi_deg', ctx.grid(:, 1).', 'eps_deg', ctx.grid(:, 2).');
r.t_s = meas.t(:).';
r.p_ave = meas.Pave(:).';
r.tau_s = meas.tauM(:).';
r.q_bin = meas.qM(:).';
r.best_index = meas.mBest - 1;
r.t_hat_s = meas.tHat;
r.psi_hat_deg = meas.psiHat;
r.eps_hat_deg = meas.epslHat;
r.d_hat_m = meas.dHat;
r.v_hat_mps = meas.vHat;
r.x_hat_m = meas.xHat(:).';
r.truth = struct('position_m', meas.truth.x(:).', 'velocity_mps', meas.truth.v(:).', ...
    'd_m', meas.truth.d, 'psi_deg', meas.truth.psi, 'eps_deg', meas.truth.epsl, 'vr_mps', meas.truth.vr);
r.edge = logical(meas.edge);
r.blocked_frames = 0;   % a blocked active link is refused (risSweepFromRequest)

% link budget at the truth of the best beam with the actual |G| (no impairments)
q = p; q.xUE = [0; 0; 0]; q.xRIS = [0; meas.truth.d; 0];
[pow0, pow1] = pathPowers(q);
g = abs(tcBeamGain(p, meas.truth.psi, meas.truth.epsl, meas.psiHat, meas.epslHat));
ris = 10*log10(pow0 * g^2) + 30;
body = 10*log10(pow1) + 30;
snrSample = ris - p.noisedBm;
r.link_budget = struct('distance_m', meas.truth.d, 'ris_path_dbm', ris, 'body_dbm', body, ...
    'noise_dbm', p.noisedBm, 'snr_sample_db', snrSample, 'snr_dft_db', snrSample + 10*log10(p.N * p.K), ...
    'gap_db', ris - body);

wN = sin(pi*(0:p.N-1)/p.N).^2;
wK = sin(pi*(0:p.K-1)/p.K).^2;
sigma2 = 10^((p.noisedBm - 30)/10) * sum(wN.^2) * sum(wK.^2) * p.noiseOn;
r.snr_dft_measured_db = 10*log10(meas.Pave(meas.mBest) / sigma2);   % Inf without noise -> null
end

function v = field(s, name, default)
if isfield(s, name), v = s.(name); else, v = default; end
end
