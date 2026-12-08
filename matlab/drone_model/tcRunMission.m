function mission = tcRunMission(scn, traj, baseSeed, progressFcn)
% TCRUNMISSION  Drone flight with RIS-based self-localization and tracking.
%   mission = tcRunMission(scn, traj, baseSeed)
%   mission = tcRunMission(scn, traj, baseSeed, progressFcn)   % @(k, nApprox) -> nothing
if nargin < 4, progressFcn = []; end
p  = scn.p;
ft = scn.frameTime;
assert(~isempty(scn.measStd), 'tcRunMission:std', 'Run tcMeasurementStd first (scn.measStd).');
sd = scn.measStd;

% ---- 1. acquisition ----
[x0, ~] = traj.stateFcn(0);
active = tcChoosePanel(scn, x0, 0);            % take-off point known
acqGrid = tcAcquisitionGrid(scn);
tAcq = -size(acqGrid, 1) * ft;
acq = tcSweep(p, scn.panels, active, acqGrid, tAcq, ft, traj.stateFcn, baseSeed);
R0 = tcMeasCov(scn.panels(active), acq.dHat, acq.psiHat, acq.epslHat, sd);
kf = tcKfInit(acq.xHat, acq.tHat, R0, 1.0);
mission.acq = acq;
mission.acqGrid = acqGrid;

% ---- 2. tracking ----
nApprox = ceil(scn.duration / (prod(scn.win) * ft));
steps = repmat(emptyStep(), 1, nApprox);
t = 0; k = 0;
while t < scn.duration
    k = k + 1;
    kf = tcKfPredict(kf, t, scn.kf.accelStd);
    xPred = kf.x(1:3);
    [active, handover] = tcChoosePanel(scn, xPred, active);
    panel = scn.panels(active);
    [~, psiP, epsP] = tcAngles(panel, xPred);
    grid = tcWindowGrid(scn, psiP, epsP);

    m = tcSweep(p, scn.panels, active, grid, t, ft, traj.stateFcn, baseSeed + k);

    kf = tcKfPredict(kf, m.tHat, scn.kf.accelStd);
    Rm = tcMeasCov(panel, m.dHat, m.psiHat, m.epslHat, sd);
    [kf, accepted, d2] = tcKfUpdatePos(kf, m.xHat, Rm, scn.kf.gate);
    if scn.kf.useVr && accepted
        kf = tcKfUpdateVr(kf, panel.pos, m.vHat, sd.v);
    end

    s = emptyStep();
    s.k = k;  s.tStart = t;  s.tHat = m.tHat;  s.active = active;  s.handover = handover && k > 1;
    s.grid = grid;  s.Pave = m.Pave;  s.mBest = m.mBest;  s.edge = m.edge;
    s.psiHat = m.psiHat;  s.epslHat = m.epslHat;  s.dHat = m.dHat;  s.vHat = m.vHat;
    s.xTrue = m.truth.x;  s.vTrue = m.truth.v;  s.vrTrue = m.truth.vr;
    s.psiTrue = m.truth.psi;  s.epslTrue = m.truth.epsl;  s.dTrue = m.truth.d;
    s.xRaw = m.xHat;  s.xPred = xPred;  s.xFilt = kf.x(1:3);  s.vFilt = kf.x(4:6);
    s.Pfilt = kf.P;  s.accepted = accepted;  s.mahal2 = d2;
    s.errRaw = norm(m.xHat - m.truth.x);
    s.errFilt = norm(kf.x(1:3) - m.truth.x);
    steps(k) = s;

    t = t + size(grid, 1) * ft;
    if ~isempty(progressFcn), progressFcn(k, nApprox); end
end
mission.steps = steps(1:k);
mission.scn = scn;
mission.baseSeed = baseSeed;

% ---- summary ----
e1 = [mission.steps.errRaw]; e2 = [mission.steps.errFilt];
mission.summary.rmseRaw  = sqrt(mean(e1.^2));
mission.summary.rmseFilt = sqrt(mean(e2.^2));
mission.summary.maeRaw   = mean(e1);
mission.summary.maeFilt  = mean(e2);
mission.summary.cycles   = k;
mission.summary.handovers = sum([mission.steps.handover]);
mission.summary.rejected = sum(~[mission.steps.accepted]);
mission.summary.edgeHits = sum([mission.steps.edge]);
mission.summary.acqError = norm(acq.xHat - acq.truth.x);
end

function s = emptyStep()
s = struct('k', 0, 'tStart', 0, 'tHat', 0, 'active', 0, 'handover', false, 'grid', [], 'Pave', [], ...
    'mBest', 0, 'edge', false, 'psiHat', 0, 'epslHat', 0, 'dHat', 0, 'vHat', 0, ...
    'xTrue', zeros(3,1), 'vTrue', zeros(3,1), 'vrTrue', 0, 'psiTrue', 0, 'epslTrue', 0, 'dTrue', 0, ...
    'xRaw', zeros(3,1), 'xPred', zeros(3,1), 'xFilt', zeros(3,1), 'vFilt', zeros(3,1), ...
    'Pfilt', zeros(6), 'accepted', true, 'mahal2', 0, 'errRaw', 0, 'errFilt', 0);
end
