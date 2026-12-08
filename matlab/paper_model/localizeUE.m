function xHat = localizeUE(p, dHat, psiHat)
% LOCALIZEUE  Eq.(7): UE position from distance dHat [m] and broadside-referenced AoD
% psiHat [deg].
az = deg2rad(-90 + psiHat);
el = pi/2;
xHat = p.xRIS + dHat * [cos(az)*sin(el); sin(az)*sin(el); cos(el)];
end
