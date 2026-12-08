function spec = tbParamSpec()
% TBPARAMSPEC  Numeric parameters that the user can change in the explorer.
%   Each entry: field (name for tbGet/tbSet), label, unit, min, max, step,
%   scale (value shown = value in p * scale), integer flag, group, note.

spec = struct('field', {}, 'label', {}, 'unit', {}, 'min', {}, 'max', {}, ...
    'step', {}, 'scale', {}, 'integer', {}, 'group', {}, 'note', {});

spec = add(spec, 'PtdBm',    'Transmit power',          'dBm', -10, 40,  1,    1,   false, 'Radar',  'Paper Fig. 6: 5 to 30 dBm');
spec = add(spec, 'noisedBm', 'Noise power per sample',  'dBm', -90, -30, 1,    1,   false, 'Radar',  'Table I: -63.64 dBm');
spec = add(spec, 'Naz',      'RIS elements, azimuth',   '',    2,   64,  1,    1,   true,  'RIS',    'Table I: 16 (Fig. 8: 64, 16, 4, 2)');
spec = add(spec, 'Nel',      'RIS elements, elevation', '',    1,   16,  1,    1,   true,  'RIS',    'Table I: 4');
spec = add(spec, 'sweepStep','Beam sweep step',         'deg', 0.1, 5,   0.1,  1,   false, 'RIS',    'Paper Fig. 7: 0.1 to 3 deg');
spec = add(spec, 'zetadB',   'RIS amplification factor','dB',  0,   60,  0.5,  1,   false, 'RIS',    'Table I: 45.532 dB');
spec = add(spec, 'tauRB',    'RIS loopback delay',      'ns',  0,   10,  0.01, 1e9, false, 'RIS',    'Table I: 1.78 ns');
spec = add(spec, 'RCS',      'RCS of the RIS body',     'm^2', 0,   100, 1,    1,   false, 'Scene',  'Table I: 19 m^2');
spec = add(spec, 'ueX',      'UE position x',           'm',  -15,  15,  0.5,  1,   false, 'Scene',  'Paper: 0 m');
spec = add(spec, 'ueY',      'UE position y',           'm',   -5,  13,  0.5,  1,   false, 'Scene',  'Paper: 0 m (RIS at y = 13.38 m)');
spec = add(spec, 'vUE',      'UE radial velocity',      'm/s',-20,  20,  0.5,  1,   false, 'Scene',  'Paper: static UE');
spec = add(spec, 'Delta',    'Averaging half-width',    'ns',  0.05, 2,  0.01, 1e9, false, 'Processing', 'Eq. (6): 0.33 ns');
spec = add(spec, 'elemPhaseErrDeg', 'Element phase error (std)', 'deg', 0, 120, 5, 1, false, 'Impairments', 'Assumption H2 (calibrated: 60 deg)');
spec = add(spec, 'pointingErrDeg',  'Pointing error (std)',      'deg', 0, 10, 0.5, 1, false, 'Impairments', 'Assumption H3 (calibrated: 2.5 deg)');
end

function spec = add(spec, field, label, unit, lo, hi, step, scale, isInt, group, note)
spec(end+1) = struct('field', field, 'label', label, 'unit', unit, 'min', lo, 'max', hi, ...
    'step', step, 'scale', scale, 'integer', isInt, 'group', group, 'note', note);
end
