function out = tbSimulate(p, psiGrid, seed, opts)
% TBSIMULATE  One full measurement with every intermediate result kept (explorer
% engine).
%   out = tbSimulate(p, psiGrid, seed)
%   out = tbSimulate(p, psiGrid, seed, opts)

if nargin < 4, opts = struct(); end
if ~isfield(opts, 'progressFcn'), opts.progressFcn = []; end
[~, defaultTrace] = min(abs(psiGrid - p.psiTrue));
if ~isfield(opts, 'traceIdx') || isempty(opts.traceIdx)
    opts.traceIdx = defaultTrace;
end

rng(seed, 'twister');

% Path gains: Eq.(8) for the RIS loopback path, radar equation for the body
d0 = norm(p.xRIS - p.xUE);
[pow0, pow1] = pathPowers(p);
gamma0 = sqrt(pow0) * exp(1j*2*pi*rand);
gamma1 = sqrt(pow1) * exp(1j*2*pi*rand);
noiseW = 10^((p.noisedBm - 30)/10);

% Hypothesis H3: random pointing error of the RIS (drawn only when enabled)
pointErr = 0;
if p.pointingErrDeg > 0
    pointErr = p.pointingErrDeg * randn;
end

% Delays and Doppler of the two paths
tau0 = 2*d0/p.c + p.tauRB;
tau1 = 2*d0/p.c;
nu   = 2*p.vUE/p.c;

% Fast-time and slow-time tones from Eq.(1)
n = (0:p.N-1)';
k = 0:p.K-1;
slowTone = exp(-1j*2*pi*p.fc*nu*k*p.T);
path0 = exp(-1j*2*pi*(p.S*tau0 + p.fc*nu)*n*p.Ts) * slowTone;
path1 = exp(-1j*2*pi*(p.S*tau1 + p.fc*nu)*n*p.Ts) * slowTone;

% Hann windows, Eq.(2)
wN = sin(pi*(0:p.N-1)'/p.N).^2;
wK = sin(pi*(0:p.K-1)'/p.K).^2;
W  = wN * wK.';

tauAxis = (0:p.NDFT-1)' / (p.S * p.Ts * p.NDFT);
nElem   = p.Naz * p.Nel;

M        = numel(psiGrid);
Pave     = zeros(M, 1);
tauM     = zeros(M, 1);
qM       = zeros(M, 1);
beamGain = zeros(M, 1);
out.cancelled = false;
out.trace = struct();

for m = 1:M
    % RIS beam gain, Eq.(1)
    elemPhase = zeros(nElem, 1);
    if p.elemPhaseErrDeg > 0
        elemPhase = deg2rad(p.elemPhaseErrDeg) * randn(nElem, 1);
    end
    beamGain(m) = risBeamGain(p, p.psiTrue, psiGrid(m) + pointErr, elemPhase);

    % Beat signal, Eq.(1)
    Y = gamma0*beamGain(m)*path0 + gamma1*path1;
    if m == opts.traceIdx
        out.trace.Yclean = Y;          % noise-free part, for display only
    end
    if p.noiseOn
        Y = Y + sqrt(noiseW/2) * (randn(p.N, p.K) + 1j*randn(p.N, p.K));
    end

    % Window, zero padding and 2D DFT, Eqs.(2)-(4)
    z = p.NDFT * p.KDFTrun * ifft2(W .* Y, p.NDFT, p.KDFTrun);
    zPow = abs(z).^2;

    % Peak, Eq.(5)
    [~, idx] = max(zPow(:));
    [pIdx, qIdx] = ind2sub(size(zPow), idx);
    tauM(m) = tauAxis(pIdx);
    qM(m)   = qIdx - 1;

    % Average power around the peak delay, Eq.(6)
    inWindow = abs(tauAxis - tauM(m)) <= p.Delta;
    Pave(m)  = mean(zPow(inWindow, qIdx));

    if m == opts.traceIdx
        out.trace.idx      = m;
        out.trace.psi      = psiGrid(m);
        out.trace.Y        = Y;
        out.trace.W        = W;
        out.trace.Yw       = W .* Y;
        out.trace.zPow     = zPow;
        out.trace.pIdx     = pIdx;
        out.trace.qIdx     = qIdx;
        out.trace.inWindow = inWindow;
    end

    if ~isempty(opts.progressFcn) && opts.progressFcn(m, M)
        out.cancelled = true;
        return
    end
end

% AoD, distance, velocity (as in runTrial)
[~, mHat] = max(Pave);
qSigned = qM - p.KDFTrun * (qM >= p.KDFTrun/2);
out.psiHat = psiGrid(mHat);
out.dHat   = (tauM(mHat) - p.tauRB) * p.c / 2;
out.vHat   = qSigned(mHat) / (p.fc * p.T * p.KDFTrun) * p.c / 2;
out.Pave   = Pave;
out.xHat   = localizeUE(p, out.dHat, out.psiHat);

% Extra quantities for display
out.psiGrid  = psiGrid;
out.mHat     = mHat;
out.tauM     = tauM;
out.qM       = qSigned;
out.beamGain = beamGain;
out.pointErr = pointErr;
out.gamma0   = gamma0;
out.gamma1   = gamma1;
out.pow0     = pow0;
out.pow1     = pow1;
out.noiseW   = noiseW;
out.d0       = d0;
out.errors.distance = abs(out.dHat - d0);
out.errors.angle    = abs(out.psiHat - p.psiTrue);
out.errors.position = norm(out.xHat - p.xUE);
end
