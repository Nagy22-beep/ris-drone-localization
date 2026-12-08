function kf = tcKfPredict(kf, t, accelStd)
% TCKFPREDICT  Predict the state to time t (constant velocity, white acceleration noise
% of standard deviation accelStd [m/s^2]).
dt = t - kf.t;
if dt <= 0, return; end
I = eye(3);
F = [I, dt*I; zeros(3), I];
Q = accelStd^2 * [dt^3/3*I, dt^2/2*I; dt^2/2*I, dt*I];
kf.x = F * kf.x;
kf.P = F * kf.P * F.' + Q;
kf.t = t;
end
