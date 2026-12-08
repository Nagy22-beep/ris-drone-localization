function R = tcMeasCov(panel, d, psi, epsl, sd)
% TCMEASCOV  Covariance of the Eq. (7) position from the standard deviations sd.d [m],
% sd.psi [deg], sd.epsl [deg], through the Jacobian of tcLocalize.
J = zeros(3, 3);
h = [1e-4, 1e-3, 1e-3];
q = [d, psi, epsl];
for i = 1:3
    a = q; b = q;
    a(i) = a(i) + h(i); b(i) = b(i) - h(i);
    J(:, i) = (tcLocalize(panel, a(1), a(2), a(3)) - tcLocalize(panel, b(1), b(2), b(3))) / (2*h(i));
end
R = J * diag([sd.d, sd.psi, sd.epsl].^2) * J.';
end
