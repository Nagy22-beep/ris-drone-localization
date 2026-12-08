function [meas, ctx] = risSweepFromRequest(msg)
% RISSWEEPFROMREQUEST  Validate a measure_request and run the drone model tcSweep on it
% (unchanged).
%   [meas, ctx] = risSweepFromRequest(msg)   msg = jsondecode of the request line
need = {'params', 'panels', 'active_index', 'grid', 'truth', 'seed', 't0_s', 'frame_time_s'};
for i = 1:numel(need)
    if ~isfield(msg, need{i})
        error('risBridge:badRequest', 'measure_request: missing field ''%s''.', need{i});
    end
end
p = risParamsFromJson(msg.params);
panels = risPanelsFromJson(msg.panels);
nP = numel(panels);
active = msg.active_index + 1;
if active < 1 || active > nP || active ~= round(active)
    error('risBridge:badRequest', 'active_index %g outside 0..%d.', msg.active_index, nP - 1);
end
if isfield(msg, 'active_panel_id') && ~isempty(msg.active_panel_id) && msg.active_panel_id ~= panels(active).id
    error('risBridge:badRequest', 'active_panel_id does not match panels[active_index].id.');
end

psi = msg.grid.psi_deg(:);
epsl = msg.grid.eps_deg(:);
if numel(psi) ~= numel(epsl) || isempty(psi)
    error('risBridge:badRequest', 'grid.psi_deg and grid.eps_deg must be non-empty and of equal length.');
end
grid = [psi, epsl];
M = size(grid, 1);
[stateFcn, ~] = risTruthStateFcn(msg.truth, M);

seed = msg.seed;
if seed ~= round(seed) || seed < 0 || seed >= 2^32
    error('risBridge:badRequest', 'seed must be an integer in [0, 2^32) for rng(seed, ''twister'').');
end

% ---- blockage ----
keep = 1:nP;
if isfield(msg, 'blocked') && ~isempty(msg.blocked)
    sets = blockedSets(msg.blocked, M);
    if any(cellfun(@(s) any(s == active - 1), sets))
        error('risBridge:unsupported', 'The active panel link is blocked: tcSweep has no blockage model (handle it in Unity).');
    end
    first = sort(sets{1});
    if any(cellfun(@(s) ~isequal(sort(s), first), sets))
        error('risBridge:unsupported', 'Blockage changes within the window: tcSweep has no per-frame blockage.');
    end
    keep = setdiff(1:nP, first + 1);
end
activeKept = find(keep == active);

meas = tcSweep(p, panels(keep), activeKept, grid, msg.t0_s, msg.frame_time_s, stateFcn, seed);

ctx.p = p;
ctx.panels = panels;
ctx.active = active;
ctx.panelId = panels(active).id;
ctx.grid = grid;
ctx.seed = seed;
ctx.removed = setdiff(1:nP, keep);
end

function sets = blockedSets(b, M)
% jsondecode gives a cell (ragged lists), an M x k matrix (equal lengths) or an empty array.
if iscell(b)
    sets = cellfun(@(x) double(x(:)).', b(:).', 'UniformOutput', false);
elseif isnumeric(b) && size(b, 1) == M
    sets = arrayfun(@(i) double(b(i, :)), 1:M, 'UniformOutput', false);
elseif isnumeric(b) && isempty(b)
    sets = repmat({zeros(1, 0)}, 1, M);
else
    error('risBridge:badRequest', 'blocked must have one entry per frame.');
end
if numel(sets) ~= M
    error('risBridge:badRequest', 'blocked has %d entries, grid has %d beams.', numel(sets), M);
end
end
