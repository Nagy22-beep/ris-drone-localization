function sd = tcMeasurementStd(scn, numRuns, baseSeed)
% TCMEASUREMENTSTD  Standard deviations of the distance, angle and radial velocity
% estimates for the Kalman filter: root-mean-square errors of numRuns beam windows with
% a static drone at the centre of the flight volume, seen from its panel, but never
% below the quantization of the grids (step / sqrt(12)); a model without impairments
% otherwise gives zero error and the filter would trust a single beam completely.
p = scn.p;
x = [scn.room(1)/2; scn.room(2)/2; 3.5];
active = tcChoosePanel(scn, x, 0);
panel = scn.panels(active);
[~, psiT, epsT] = tcAngles(panel, x);
grid = tcWindowGrid(scn, psiT, epsT);
st = @(t) deal(x, zeros(3, 1));
e = zeros(numRuns, 4);
for r = 1:numRuns
    m = tcSweep(p, scn.panels, active, grid, 0, scn.frameTime, st, baseSeed + r);
    e(r, :) = [m.dHat - m.truth.d, m.psiHat - m.truth.psi, m.epslHat - m.truth.epsl, m.vHat - m.truth.vr];
end
rmsE = sqrt(mean(e.^2, 1));
quant = [p.c/(2*p.S*p.Ts*p.NDFT), scn.azStep, scn.elStep, p.c/(2*p.fc*p.T*p.KDFTrun)] / sqrt(12);
v = max(rmsE, quant);
sd.d = v(1); sd.psi = v(2); sd.epsl = v(3); sd.v = v(4);
sd.rms = rmsE; sd.quant = quant; sd.numRuns = numRuns; sd.point = x; sd.panel = active;
end
