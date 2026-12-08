function [stateFcn, T] = risTruthStateFcn(tj, numFrames)
% RISTRUTHSTATEFCN  stateFcn(t) -> [x, v] from the truth samples of a measure_request.
T = tj.t_s(:);
P = reshape3(tj.position_m, numel(T), 'position_m');
V = reshape3(tj.velocity_mps, numel(T), 'velocity_mps');
if numel(T) ~= numFrames
    error('risBridge:badRequest', 'truth has %d samples, grid has %d beams (one per frame).', numel(T), numFrames);
end
if any(diff(T) <= 0)
    error('risBridge:badRequest', 'truth.t_s must increase.');
end
stateFcn = @(t) lookup(t, T, P, V);
end

function M = reshape3(a, n, name)
if isequal(size(a), [n, 3])
    M = a;
elseif numel(a) == 3 && n == 1
    M = a(:).';
else
    error('risBridge:badRequest', 'truth.%s must be %d x 3.', name, n);
end
end

function [x, v] = lookup(t, T, P, V)
[dt, k] = min(abs(T - t));
if dt <= 1e-9
    x = P(k, :).'; v = V(k, :).';
elseif t < T(1)
    x = P(1, :).' + V(1, :).' * (t - T(1)); v = V(1, :).';
elseif t > T(end)
    x = P(end, :).' + V(end, :).' * (t - T(end)); v = V(end, :).';
else
    hi = find(T > t, 1); lo = hi - 1;
    u = (t - T(lo)) / (T(hi) - T(lo));
    x = ((1 - u) * P(lo, :) + u * P(hi, :)).';
    v = ((1 - u) * V(lo, :) + u * V(hi, :)).';
end
end
