function p = tbDefaultParams(preset)
% TBDEFAULTPARAMS  Parameters of a preset.
%   p = tbDefaultParams('paper')       Table I of the paper (paperParameters)
%   p = tbDefaultParams('calibrated')  paper model + assumed hardware impairments

if nargin < 1, preset = 'paper'; end
p = paperParameters();
switch lower(preset)
    case 'paper'
    case 'calibrated'
        p = calibratedParameters(p);
    otherwise
        error('tbDefaultParams:preset', 'Unknown preset "%s" (use paper or calibrated).', preset);
end
p.KDFTrun = 128;
p = tbGeometry(p);
end
