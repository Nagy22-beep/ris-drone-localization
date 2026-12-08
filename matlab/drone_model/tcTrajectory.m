function traj = tcTrajectory(scn)
% TCTRAJECTORY  Closed flight path through the warehouse at constant speed.
%   traj.stateFcn(t) -> [x, v]: true position and velocity at time t [s].
%   For t < 0 the drone hovers at the start point.
a = linspace(0, 2*pi, 20001);
P = [15 + 11*cos(a); 10 + 6*sin(2*a); 3.5 + 1.5*sin(a)];
s = [0, cumsum(sqrt(sum(diff(P, 1, 2).^2, 1)))];
traj.length = s(end);
traj.period = s(end) / scn.speed;
traj.s = s;
traj.P = P;
traj.speed = scn.speed;
traj.stateFcn = @(t) trajState(t, s, P, scn.speed);
end

function [x, v] = trajState(t, s, P, speed)
if t < 0
    x = P(:, 1);
    v = zeros(3, 1);
    return
end
L = s(end);
x = posAt(mod(speed*t, L), s, P);
h = 1e-3;
xa = posAt(mod(speed*(t + h), L), s, P);
xb = posAt(mod(speed*max(t - h, 0), L), s, P);
v = (xa - xb) / (h + min(h, t));
end

function x = posAt(sq, s, P)
x = interp1(s.', P.', sq).';
end
