function name = tbPresetName(p)
% TBPRESETNAME  'paper', 'calibrated' or 'custom', by comparing p with the presets.
%   The run options (seed, Doppler DFT size, noise switch) are not compared.
name = 'custom';
for c = {'paper', 'calibrated'}
    ref = tbDefaultParams(c{1});
    if sameModel(p, ref)
        name = c{1};
        return
    end
end
end

function tf = sameModel(a, b)
ignore = {'KDFTrun', 'noiseOn', 'psiTrue'};
f = setdiff(fieldnames(b), ignore);
tf = true;
for i = 1:numel(f)
    x = a.(f{i}); y = b.(f{i});
    if isnumeric(y) && isnumeric(x) && isequal(size(x), size(y))
        same = all(abs(x(:) - y(:)) <= 1e-9 * max(abs(y(:)), eps));
    else
        same = isequal(x, y);
    end
    if ~same
        tf = false;
        return
    end
end
end
