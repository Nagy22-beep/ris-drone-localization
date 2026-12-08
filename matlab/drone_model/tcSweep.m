function meas = tcSweep(p, panels, active, grid, t0, frameTime, stateFcn, seed)
% TCSWEEP  One beam sweep (or beam window) of the active RIS panel while the drone
% moves: one frame of K chirps per beam, geometry updated per frame.
%   meas = tcSweep(p, panels, active, grid, t0, frameTime, stateFcn, seed)
%   p          radar and RIS parameters (paperParameters fields)
%   panels     struct array: pos (3x1), R (3x3, tcPanelFrame)
%   active     index of the panel that steers its beam and retransmits
%   grid       M x 2 steering directions [psi, epsl] in deg, one per frame
%   t0         time of the first frame [s]; frame m starts at t0 + (m-1)*frameTime
%   stateFcn   @(t) -> [x (3x1), v (3x1)]: true drone position and velocity
%   seed       random seed of this sweep

rng(seed, 'twister');
M  = size(grid, 1);
nP = numel(panels);
pa = panels(active);
bodyOrder = [active, setdiff(1:nP, active)];

% Random phases of the paths (constant during the sweep)
phase0 = rand;
phaseB = zeros(1, nP);
for j = bodyOrder
    phaseB(j) = rand;
end
noiseW = 10^((p.noisedBm - 30)/10);

% Pointing error: azimuth, and elevation for a 2D grid
is2D = any(grid(:, 2) ~= grid(1, 2));
pointAz = 0; pointEl = 0;
if p.pointingErrDeg > 0
    pointAz = p.pointingErrDeg * randn;
    if is2D
        pointEl = p.pointingErrDeg * randn;
    end
end

n = (0:p.N-1)';
k = 0:p.K-1;
wN = sin(pi*(0:p.N-1)'/p.N).^2;
wK = sin(pi*(0:p.K-1)'/p.K).^2;
W  = wN * wK.';
tauAxis = (0:p.NDFT-1)' / (p.S * p.Ts * p.NDFT);
nElem = p.Naz * p.Nel;

Pave = zeros(M, 1); tauM = zeros(M, 1); qM = zeros(M, 1); t = zeros(M, 1);
for m = 1:M
    t(m) = t0 + (m-1) * frameTime;
    [x, v] = stateFcn(t(m));
    [d0, psiT, epsT] = tcAngles(pa, x);
    vr0 = radialVelocity(pa.pos, x, v);

    % RIS retransmitted path of the active panel, Eq. (8)
    [pow0, ~] = pathPowers(atDistance(p, d0));
    gamma0 = sqrt(pow0) * exp(1j*2*pi*phase0);

    elemPhase = zeros(nElem, 1);
    if p.elemPhaseErrDeg > 0
        elemPhase = deg2rad(p.elemPhaseErrDeg) * randn(nElem, 1);
    end
    G = tcBeamGain(p, psiT, epsT, grid(m, 1) + pointAz, grid(m, 2) + pointEl, elemPhase);

    tau0 = 2*d0/p.c + p.tauRB;
    nu0  = 2*vr0/p.c;
    slowTone0 = exp(-1j*2*pi*p.fc*nu0*k*p.T);
    path0 = exp(-1j*2*pi*(p.S*tau0 + p.fc*nu0)*n*p.Ts) * slowTone0;
    Y = gamma0*G*path0;

    % Body reflection of every panel, radar equation
    for j = bodyOrder
        dj = norm(x(:) - panels(j).pos(:));
        [~, powj] = pathPowers(atDistance(p, dj));
        gj = sqrt(powj) * exp(1j*2*pi*phaseB(j));
        nuj = 2*radialVelocity(panels(j).pos, x, v)/p.c;
        tauj = 2*dj/p.c;
        slowTonej = exp(-1j*2*pi*p.fc*nuj*k*p.T);
        pathj = exp(-1j*2*pi*(p.S*tauj + p.fc*nuj)*n*p.Ts) * slowTonej;
        Y = Y + gj*pathj;
    end
    if p.noiseOn
        Y = Y + sqrt(noiseW/2) * (randn(p.N, p.K) + 1j*randn(p.N, p.K));
    end

    % Eqs. (2)-(6)
    z = p.NDFT * p.KDFTrun * ifft2(W .* Y, p.NDFT, p.KDFTrun);
    zPow = abs(z).^2;
    [~, idx] = max(zPow(:));
    [pIdx, qIdx] = ind2sub(size(zPow), idx);
    tauM(m) = tauAxis(pIdx);
    qM(m)   = qIdx - 1;
    inWindow = abs(tauAxis - tauM(m)) <= p.Delta;
    Pave(m)  = mean(zPow(inWindow, qIdx));
end

[~, mBest] = max(Pave);
q = qM(mBest);
if q >= p.KDFTrun/2
    q = q - p.KDFTrun;
end
meas.grid    = grid;
meas.t       = t;
meas.Pave    = Pave;
meas.tauM    = tauM;
meas.qM      = qM;
meas.active  = active;
meas.mBest   = mBest;
meas.tHat    = t(mBest);
meas.psiHat  = grid(mBest, 1);
meas.epslHat = grid(mBest, 2);
meas.dHat    = (tauM(mBest) - p.tauRB) * p.c / 2;
meas.vHat    = q / (p.fc * p.T * p.KDFTrun) * p.c / 2;
meas.xHat    = tcLocalize(pa, meas.dHat, meas.psiHat, meas.epslHat);

[x, v] = stateFcn(meas.tHat);
[meas.truth.d, meas.truth.psi, meas.truth.epsl] = tcAngles(pa, x);
meas.truth.x  = x(:);
meas.truth.v  = v(:);
meas.truth.vr = radialVelocity(pa.pos, x, v);

uAz = unique(grid(:, 1)); uEl = unique(grid(:, 2));
onEdgeAz = numel(uAz) > 1 && any(meas.psiHat == uAz([1 end]));
onEdgeEl = numel(uEl) > 1 && any(meas.epslHat == uEl([1 end]));
meas.edge = onEdgeAz || onEdgeEl;
end

function q = atDistance(p, d)
% parameters whose UE-RIS distance is d (so that pathPowers can be reused)
q = p;
q.xUE  = [0; 0; 0];
q.xRIS = [0; d; 0];
end

function vr = radialVelocity(pos, x, v)
r = x(:) - pos(:);
vr = (v(:).' * r) / norm(r);
end
