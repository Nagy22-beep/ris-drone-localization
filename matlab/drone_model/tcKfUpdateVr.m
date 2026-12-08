function kf = tcKfUpdateVr(kf, panelPos, vr, sigma)
% TCKFUPDATEVR  Extended Kalman update with the radial velocity estimate (velocity along
% the line panel -> drone), h(x) = u' * v, u = (p - p_RIS)/|p - p_RIS|.
p = kf.x(1:3); v = kf.x(4:6);
r = p - panelPos(:);
rn = norm(r);
u = r / rn;
h = u.' * v;
H = [((v - (u.'*v)*u) / rn).', u.'];
S = H*kf.P*H.' + sigma^2;
K = kf.P*H.' / S;
kf.x = kf.x + K*(vr - h);
IKH = eye(6) - K*H;
kf.P = IKH*kf.P*IKH.' + K*sigma^2*K.';
end
