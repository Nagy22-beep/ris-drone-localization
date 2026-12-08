function mae = monteCarloPoint(p, psiGrid, numRuns, baseSeed)
% Mean absolute errors [distance, angle, position] over numRuns trials.
dErr = zeros(numRuns, 1);
aErr = zeros(numRuns, 1);
xErr = zeros(numRuns, 1);
d0 = norm(p.xRIS - p.xUE);
parfor r = 1:numRuns
    out = runTrial(p, psiGrid, baseSeed + r, false);
    dErr(r) = abs(out.dHat - d0);
    aErr(r) = abs(out.psiHat - p.psiTrue);
    xErr(r) = norm(out.xHat - p.xUE);
end
mae = [mean(dErr), mean(aErr), mean(xErr)];
end
