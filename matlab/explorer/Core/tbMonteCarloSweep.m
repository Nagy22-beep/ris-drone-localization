function mc = tbMonteCarloSweep(p, figId, values, numRuns, baseSeed, opts)
% TBMONTECARLOSWEEP  One of the paper's Monte Carlo figures (6, 7 or 8).
%   mc = tbMonteCarloSweep(p, figId, values, numRuns, baseSeed, opts)
if nargin < 6, opts = struct(); end
if ~isfield(opts, 'useParallel'), opts.useParallel = false; end
if ~isfield(opts, 'progressFcn'), opts.progressFcn = []; end

curve = tbPaperCurve(figId);
n = numel(values);
mc.figId    = figId;
mc.field    = curve.field;
mc.values   = values(:).';
mc.numRuns  = numRuns;
mc.baseSeed = baseSeed;
mc.preset   = tbPresetName(p);
mc.p        = p;
mc.mae      = nan(n, 3);
mc.aErr     = cell(n, 1);
mc.dErr     = cell(n, 1);
mc.paper    = curve;
mc.paperMae = nan(n, 3);              % paper values at the same points (NaN where the paper has none)
for i = 1:n
    j = find(abs(curve.values - values(i)) < 1e-9, 1);
    if ~isempty(j)
        mc.paperMae(i, :) = curve.mae(j, :);
    end
end
mc.cancelled = false;
mc.done     = 0;

for i = 1:n
    pPoint = p;
    pPoint.(curve.field) = values(i);
    r = tbRunMany(pPoint, -45:pPoint.sweepStep:45, numRuns, baseSeed, opts.useParallel);
    mc.mae(i, :) = r.mae;
    mc.aErr{i}   = r.aErr;
    mc.dErr{i}   = r.dErr;
    mc.done      = i;
    if ~isempty(opts.progressFcn) && opts.progressFcn(i, n, mc)
        mc.cancelled = i < n;
        return
    end
end
end
