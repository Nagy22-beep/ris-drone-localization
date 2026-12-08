function [kf, accepted, d2] = tcKfUpdatePos(kf, z, R, gate)
% TCKFUPDATEPOS  Position measurement update (Eq. (7) estimate z, covariance R).
H = [eye(3), zeros(3)];
r = z(:) - H*kf.x;
S = H*kf.P*H.' + R;
d2 = r.' / S * r;
accepted = d2 <= gate;
if ~accepted, return; end
K = kf.P*H.' / S;
kf.x = kf.x + K*r;
IKH = eye(6) - K*H;
kf.P = IKH*kf.P*IKH.' + K*R*K.';
end
