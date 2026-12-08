function pw = tbBeamPattern(p, psiSteer, model, sigmaDeg)
% TBBEAMPATTERN  Expected beam power |G|^2 versus steering angle (no noise).
%   pw = tbBeamPattern(p, psiSteer, model, sigmaDeg)
%   psiSteer  steering angles [deg]; the UE is at the true AoD p.psiTrue
%   model     'eq1' (round trip, Eq. 1) or 'footnote2' (one way)
%   sigmaDeg  std of the random element phase error [deg]
X = risElementPositions(p.Naz, p.Nel, p.dElem);
phaseTrue = X.' * waveVector(p.psiTrue, p.lambda);
G = zeros(size(psiSteer));
f = 2;
if strcmp(model, 'footnote2')
    f = 1;
end
for i = 1:numel(psiSteer)
    phaseSteer = X.' * waveVector(psiSteer(i), p.lambda);
    G(i) = sum(exp(1j*(f*phaseTrue - f*phaseSteer)));
end
s2 = deg2rad(sigmaDeg)^2;
pw = abs(G).^2 * exp(-s2) + size(X, 2) * (1 - exp(-s2));
end
