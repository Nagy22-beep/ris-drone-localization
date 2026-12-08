function files = tbExport(kind, data, folder, stamp)
% TBEXPORT  Write results as MAT, CSV and JSON (MATLAB-to-Unity bridge, schema 1).
%   files = tbExport('run', struct('res', res, 'p', p, 'seed', seed), folder, stamp)
%   files = tbExport('mc',  mc, folder, stamp)
if ~exist(folder, 'dir'), mkdir(folder); end
files = {};
switch kind
    case 'run'
        res = data.res; p = data.p;
        base = fullfile(folder, sprintf('%s_run_seed%d', stamp, data.seed));
        save([base '.mat'], '-struct', 'data');
        files{end+1} = [base '.mat'];

        T = table(res.psiGrid(:), echo_dBm(res.Pave(:), p), 1e9*res.tauM(:), res.qM(:), abs(res.beamGain(:)), ...
            'VariableNames', {'angle_deg', 'p_ave_dBm', 'peak_delay_ns', 'peak_doppler_bin', 'abs_beam_gain'});
        writetable(T, [base '_beams.csv']);
        files{end+1} = [base '_beams.csv'];

        ax = tbAxes(p);
        prof = res.trace.zPow(:, res.trace.qIdx);
        T2 = table(ax.dist, echo_dBm(prof, p), 'VariableNames', {'distance_m', 'power_dBm'});
        writetable(T2, [base '_profile.csv']);
        files{end+1} = [base '_profile.csv'];

        msg = struct('type', 'run_result', 'schema_version', 1, ...
            'run_id', sprintf('trackB_%s_seed%d', tbPresetName(p), data.seed), ...
            'params', struct('P_dBm', p.PtdBm, 'N_az', p.Naz, 'N_el', p.Nel, 'sweep_step_deg', p.sweepStep, ...
                'fc_Hz', p.fc, 'B_Hz', p.B, 'model', p.risModel, ...
                'elem_phase_err_deg', p.elemPhaseErrDeg, 'pointing_err_deg', p.pointingErrDeg), ...
            'truth', struct('ue_m', p.xUE(:).', 'ris_m', p.xRIS(:).', 'aod_deg', [p.psiTrue 0], 'distance_m', res.d0), ...
            'sweep', struct('phi_az_deg', res.psiGrid(:).', 'p_ave_dBm', echo_dBm(res.Pave(:), p).'), ...
            'estimate', struct('aod_deg', [res.psiHat 0], 'distance_m', res.dHat, 'velocity_mps', res.vHat, ...
                'position_m', res.xHat(:).'), ...
            'error', struct('distance_m', res.errors.distance, 'aod_deg', res.errors.angle, 'position_m', res.errors.position), ...
            'range_profile', struct('range_m', ax.dist(:).', 'power_dBm', echo_dBm(prof, p).'));
        writeJson(msg, [base '.json']);
        files{end+1} = [base '.json'];

    case 'mc'
        mc = data;
        base = fullfile(folder, sprintf('%s_montecarlo_%s_%s_%druns', stamp, mc.figId, mc.preset, mc.numRuns));
        save([base '.mat'], 'mc');
        files{end+1} = [base '.mat'];

        n = mc.done;
        T = table(mc.values(1:n).', mc.mae(1:n, 1), mc.mae(1:n, 2), mc.mae(1:n, 3), ...
            mc.paperMae(1:n, 1), mc.paperMae(1:n, 2), mc.paperMae(1:n, 3), ...
            'VariableNames', {mc.field, 'mae_distance_m', 'mae_angle_deg', 'mae_position_m', ...
            'paper_distance_m', 'paper_angle_deg', 'paper_position_m'});
        writetable(T, [base '.csv']);
        files{end+1} = [base '.csv'];

        names = struct('PtdBm', 'P_dBm', 'sweepStep', 'sweep_step_deg', 'Naz', 'N_az');
        msgs = cell(1, n);
        for i = 1:n
            msgs{i} = struct('type', 'mc_summary', 'schema_version', 1, ...
                'sweep_variable', names.(mc.field), 'value', mc.values(i), ...
                'mae', struct('distance_m', mc.mae(i, 1), 'aod_deg', mc.mae(i, 2), 'position_m', mc.mae(i, 3)), ...
                'runs', mc.numRuns);
        end
        writeJson(msgs, [base '.json']);
        files{end+1} = [base '.json'];

    otherwise
        error('tbExport:kind', 'Unknown export kind "%s".', kind);
end
end

function v = echo_dBm(zPow, p)
v = 10*log10(zPow / ((p.N/2) * (p.K/2))^2 / 1e-3);
end

function writeJson(s, file)
tmp = [file '.tmp'];
fid = fopen(tmp, 'w');
assert(fid > 0, 'tbExport:open', 'Cannot write %s.', tmp);
fwrite(fid, jsonencode(s, 'PrettyPrint', true), 'char');
fclose(fid);
movefile(tmp, file, 'f');
end
