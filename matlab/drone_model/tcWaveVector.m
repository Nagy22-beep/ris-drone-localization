function g = tcWaveVector(psi, epsl, lambda)
% TCWAVEVECTOR  Wavenumber vector g(theta) of the paper, with azimuth and
% elevation: az = -90 deg + psi, el = 90 deg - epsl.
az = deg2rad(-90 + psi);
el = pi/2 - deg2rad(epsl);
g  = 2*pi/lambda * [cos(az)*sin(el); sin(az)*sin(el); cos(el)];
end
