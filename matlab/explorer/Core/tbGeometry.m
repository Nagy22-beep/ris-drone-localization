function [p, g] = tbGeometry(p)
% TBGEOMETRY  True AoD and distance from the UE and RIS positions.
%   [p, g] = tbGeometry(p) sets p.psiTrue from p.xUE and p.xRIS and returns
%   the geometry summary g with fields d0, psiTrue, dRISpeak, dmax,
%   inSweep, inRange and warnings (cell array of text).

dx = p.xUE(1) - p.xRIS(1);
dy = p.xUE(2) - p.xRIS(2);
p.psiTrue = atan2d(dx, -dy);

g.d0       = hypot(dx, dy);
g.psiTrue  = p.psiTrue;
g.dmax     = p.c / (2 * p.S * p.Ts);            % largest distance on the DFT axis
g.dRISpeak = g.d0 + p.tauRB * p.c / 2;          % where the RIS peak appears on that axis
g.inSweep  = abs(p.psiTrue) <= 45;
g.inRange  = g.dRISpeak < g.dmax;
g.warnings = {};
if ~g.inSweep
    g.warnings{end+1} = sprintf('The true AoD (%.1f deg) is outside the beam sweep (-45 to 45 deg).', p.psiTrue);
end
if ~g.inRange
    g.warnings{end+1} = sprintf('The RIS peak (%.2f m) is beyond the largest measurable distance (%.2f m).', ...
        g.dRISpeak, g.dmax);
end
if g.d0 < 0.5
    g.warnings{end+1} = 'The UE is closer than 0.5 m to the RIS (far-field model not valid).';
end
end
