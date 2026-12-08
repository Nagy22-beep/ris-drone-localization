function r = tbRunMany(p, psiGrid, numRuns, baseSeed, useParallel)
% TBRUNMANY  Repeated measurements (Monte Carlo) with the paper model trial function.
%   r = tbRunMany(p, psiGrid, numRuns, baseSeed, useParallel)
if nargin < 5, useParallel = false; end
psiHat = zeros(numRuns, 1);
dHat   = zeros(numRuns, 1);
xErr   = zeros(numRuns, 1);
maxWorkers = 0;                      % 0 = run in the client (no pool)
if useParallel
    maxWorkers = Inf;
end
parfor (k = 1:numRuns, maxWorkers)
    out = runTrial(p, psiGrid, baseSeed + k, false);
    psiHat(k) = out.psiHat;
    dHat(k)   = out.dHat;
    xErr(k)   = norm(out.xHat - p.xUE);
end
d0 = norm(p.xRIS - p.xUE);
r.psiHat = psiHat;
r.dHat   = dHat;
r.aErr   = abs(psiHat - p.psiTrue);
r.dErr   = abs(dHat - d0);
r.xErr   = xErr;
r.mae    = [mean(r.dErr), mean(r.aErr), mean(r.xErr)];
end
