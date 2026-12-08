function p = tbSet(p, field, v)
% TBSET  Change one parameter (units of p) and update the dependent geometry.
%   Fields: those of tbParamSpec, plus 'risModel' ('eq1' or 'footnote2'),
%   'noiseOn' (logical) and 'KDFTrun' (Doppler DFT size of a run).
switch field
    case 'ueX', p.xUE(1) = v;
    case 'ueY', p.xUE(2) = v;
    case 'risModel'
        assert(any(strcmp(v, {'eq1', 'footnote2'})), 'tbSet:risModel', 'risModel must be eq1 or footnote2.');
        p.risModel = v;
    case 'noiseOn', p.noiseOn = logical(v);
    otherwise
        assert(isfield(p, field), 'tbSet:field', 'Unknown parameter "%s".', field);
        p.(field) = v;
end
p = tbGeometry(p);
end
