function panels = risPanelsFromJson(pj)
% RISPANELSFROMJSON  Bridge "panels" array -> struct array with pos (3x1), normal, R,
% id, name.
if iscell(pj), pj = [pj{:}]; end
if isempty(pj)
    error('risBridge:badRequest', 'panels must not be empty.');
end
panels = struct('id', {}, 'name', {}, 'pos', {}, 'normal', {}, 'R', {});
for i = 1:numel(pj)
    q = pj(i);
    if ~isfield(q, 'position_m') || numel(q.position_m) ~= 3 || ~isfield(q, 'normal') || numel(q.normal) ~= 3
        error('risBridge:badRequest', 'panels(%d) needs position_m and normal (3 values each).', i);
    end
    n = q.normal(:) / norm(q.normal);
    panels(i).id = q.id;
    panels(i).name = '';
    if isfield(q, 'name'), panels(i).name = q.name; end
    panels(i).pos = q.position_m(:);
    panels(i).normal = n;
    panels(i).R = risPanelFrame(n);
end
end

function R = risPanelFrame(n)
% Local frame of a panel: u = unit(e_z x n), y = -n, z = u x (-n).
ez = [0; 0; 1];
u = cross(ez, n);
if norm(u) < 1e-9
    error('risBridge:badRequest', 'A panel normal must not be vertical.');
end
u = u / norm(u);
R = [u, -n, cross(u, -n)];
end
