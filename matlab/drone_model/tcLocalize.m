function x = tcLocalize(panel, d, psi, epsl)
% TCLOCALIZE  Eq. (7) of the paper in 3D world coordinates.
%   x = panel.pos + d * R * [cos(az) sin(el); sin(az) sin(el); cos(el)]
%   with az = -90 deg + psi and el = 90 deg - epsl.
az = deg2rad(-90 + psi);
el = pi/2 - deg2rad(epsl);
x = panel.pos(:) + d * (panel.R * [cos(az)*sin(el); sin(az)*sin(el); cos(el)]);
end
