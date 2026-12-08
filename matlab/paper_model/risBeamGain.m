function gain = risBeamGain(p, psiTrue, psiSteer, elemPhase)
% RISBEAMGAIN  Complex RIS beam gain for true AoD psiTrue and steering angle psiSteer
% [deg].
%   'eq1'       a^T(theta) Omega_m a(theta), Eq.(1). Peak value N_RIS.
%   'footnote2': separate Tx/Rx arrays (footnote 2). Tx beam steered with
%                 exp(-j X^T g(phi_m)) (one way), Rx beam fixed on the UE.
%                 Normalized by N_RIS so that the broadside power equals Eq.(1),
%                 which keeps the beam-to-body gap of Fig. 5.
%   elemPhase   optional per-element phase error [rad] (default zeros).
X = risElementPositions(p.Naz, p.Nel, p.dElem);
if nargin < 4
    elemPhase = zeros(size(X, 2), 1);
end
phaseTrue  = X.' * waveVector(psiTrue, p.lambda);
phaseSteer = X.' * waveVector(psiSteer, p.lambda);

if strcmp(p.risModel, 'footnote2')
    gain = sum(exp(1j*(phaseTrue - phaseSteer + elemPhase)));
else
    gain = sum(exp(1j*(2*phaseTrue - 2*phaseSteer + elemPhase)));
end
end
