function [d, psi, epsl] = tcAngles(panel, x)
% TCANGLES  Distance and angles of a world point x seen from a panel.
%   psi  azimuth from the broadside [deg], positive towards local x
%   epsl elevation offset [deg], 90 deg - el, positive upwards
v = panel.R.' * (x(:) - panel.pos(:));
d = norm(v);
psi  = atan2d(v(1), -v(2));
epsl = 90 - acosd(v(3) / d);
end
