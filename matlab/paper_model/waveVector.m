function g = waveVector(psi, lambda)
% Wavenumber vector g(theta) of the paper for broadside-referenced azimuth psi [deg].
az = deg2rad(-90 + psi);
el = pi/2;
g  = 2*pi/lambda * [cos(az)*sin(el); sin(az)*sin(el); cos(el)];
end
