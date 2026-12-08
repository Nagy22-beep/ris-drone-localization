function kf = tcKfInit(x0, t0, Ppos, velStd)
% TCKFINIT  Constant-velocity Kalman filter, state [position; velocity] (6 x 1).
kf.x = [x0(:); zeros(3, 1)];
kf.P = blkdiag(Ppos, velStd^2 * eye(3));
kf.t = t0;
end
