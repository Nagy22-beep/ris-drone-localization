function gain = tcBeamGain(p, psiTrue, epsTrue, psiSteer, epsSteer, elemPhase)
% TCBEAMGAIN  RIS beam gain a^T Omega_m a with a two-dimensional steering direction
% (azimuth psi, elevation offset epsl).
X = risElementPositions(p.Naz, p.Nel, p.dElem);
if nargin < 6
    elemPhase = zeros(size(X, 2), 1);
end
phaseTrue  = X.' * tcWaveVector(psiTrue, epsTrue, p.lambda);
phaseSteer = X.' * tcWaveVector(psiSteer, epsSteer, p.lambda);
if strcmp(p.risModel, 'footnote2')
    gain = sum(exp(1j*(phaseTrue - phaseSteer + elemPhase)));
else
    gain = sum(exp(1j*(2*phaseTrue - 2*phaseSteer + elemPhase)));
end
end
