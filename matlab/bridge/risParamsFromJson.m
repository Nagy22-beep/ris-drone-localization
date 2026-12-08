function p = risParamsFromJson(pj)
% RISPARAMSFROMJSON  Bridge "params" object -> paperParameters struct
% (docs/bridge-protocol.md 3.5).
p = paperParameters();
map = { 'fc', 'fc_hz'; 'B', 'bandwidth_hz'; 'T', 'chirp_s'; 'N', 'n_samples'; 'K', 'k_chirps'; ...
        'NDFT', 'n_dft'; 'KDFT', 'k_dft'; 'KDFTrun', 'k_dft_run'; 'PtdBm', 'pt_dbm'; 'GtrxdBi', 'gtrx_dbi'; ...
        'RCS', 'rcs_m2'; 'zetadB', 'zeta_db'; 'noisedBm', 'noise_dbm'; 'tauRB', 'tau_rb_s'; 'Delta', 'delta_s'; ...
        'Naz', 'n_az'; 'Nel', 'n_el'; 'sweepStep', 'sweep_step_deg' };
for i = 1:size(map, 1)
    key = map{i, 2};
    if ~isfield(pj, key) || ~isnumeric(pj.(key)) || ~isscalar(pj.(key))
        error('risBridge:badRequest', 'params.%s is missing or not a number.', key);
    end
    p.(map{i, 1}) = pj.(key);
end
if ~isfield(pj, 'beam_model') || ~any(strcmp(pj.beam_model, {'eq1', 'footnote2'}))
    error('risBridge:badRequest', 'params.beam_model must be "eq1" or "footnote2".');
end
p.risModel = pj.beam_model;
p.noiseOn = optional(pj, 'noise_on', true);
p.elemPhaseErrDeg = optional(pj, 'elem_phase_err_deg', 0);
p.pointingErrDeg = optional(pj, 'pointing_err_deg', 0);
if optional(pj, 'weather_loss_db_per_km', 0) > 0
    error('risBridge:unsupported', 'weather_loss_db_per_km > 0 has no MATLAB model.');
end
% derived fields (paperParameters)
p.lambda = p.c / p.fc;
p.Ts = p.T / p.N;
p.S = p.B / p.T;
p.dElem = p.lambda / 2;
end

function v = optional(s, key, default)
if isfield(s, key) && ~isempty(s.(key))
    v = s.(key);
else
    v = default;
end
end
