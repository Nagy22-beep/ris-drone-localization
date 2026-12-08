function [pow0, pow1] = pathPowers(p)
% PATHPOWERS  Squared path gains [W] before the RIS beam gain.
%   pow0: RIS loopback path, Eq.(8)
%   pow1: physical reflection from the RIS body, radar equation (Sec. IV-B)
d0    = norm(p.xRIS - p.xUE);
PtW   = 10^((p.PtdBm - 30)/10);
Gtrx  = 10^(p.GtrxdBi/10);
zeta  = 10^(p.zetadB/10);
gUR2  = (p.lambda/(4*pi*d0))^2;              % |gamma_UR|^2 = |gamma_RU|^2
pow0  = PtW * Gtrx * gUR2 * zeta * gUR2;
pow1  = PtW * Gtrx * p.RCS * p.lambda^2 / ((4*pi)^3 * d0^4);
end
