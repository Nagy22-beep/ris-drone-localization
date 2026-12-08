function out = runTrial(p, psiGrid, seed, keepMap)
% RUNTRIAL  One full measurement: sweep all RIS beams, estimate AoD, distance, position.
%   out.psiHat [deg], out.dHat [m], out.vHat [m/s], out.xHat [m], out.Pave,
%   out.mapBroadside (|z|^2 of the beam closest to 0 deg, only if keepMap).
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
tau0 = 2*d0/p.c + p.tauRB;   % RIS retransmission (includes loopback delay)
tau1 = 2*d0/p.c;             % physical reflection from the RIS body
nu   = 2*p.vUE/p.c;          % normalized Doppler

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

M     = numel(psiGrid);
Pave  = zeros(M, 1);
tauM  = zeros(M, 1);
qM    = zeros(M, 1);
[~, mBroadside] = min(abs(psiGrid));
out.mapBroadside = [];

for m = 1:M
    % RIS beam gain, Eq.(1)
    elemPhase = zeros(nElem, 1);
    if p.elemPhaseErrDeg > 0
        elemPhase = deg2rad(p.elemPhaseErrDeg) * randn(nElem, 1);
    end
    beamGain = risBeamGain(p, p.psiTrue, psiGrid(m) + pointErr, elemPhase);

    % Beat signal, Eq.(1)
    Y = gamma0*beamGain*path0 + gamma1*path1;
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

    if keepMap && m == mBroadside
        out.mapBroadside = zPow;
    end
end

% AoD, distance, velocity
[~, mHat] = max(Pave);
q = qM(mHat);
if q >= p.KDFTrun/2
    q = q - p.KDFTrun;
end
out.psiHat = psiGrid(mHat);
out.dHat   = (tauM(mHat) - p.tauRB) * p.c / 2;
out.vHat   = q / (p.fc * p.T * p.KDFTrun) * p.c / 2;
out.Pave   = Pave;

% Localization, Eq.(7)
out.xHat = localizeUE(p, out.dHat, out.psiHat);
end
