function [active, changed, valid] = tcChoosePanel(scn, x, current)
% TCCHOOSEPANEL  Panel that the drone should use at (predicted) position x.
nP = numel(scn.panels);
valid = false(1, nP);
score = -inf(1, nP);
for i = 1:nP
    [d, psi, epsl] = tcAngles(scn.panels(i), x);
    front = (scn.panels(i).R(:, 2).' * (x(:) - scn.panels(i).pos)) < 0;   % local y < 0
    valid(i) = front && d >= scn.dmin && d <= scn.dmax && abs(psi) <= scn.azLim && abs(epsl) <= scn.elLim;
    if valid(i)
        score(i) = -40*log10(d);
    end
end
[best, iBest] = max(score);
active = current;
if current == 0 || ~valid(current)
    if isfinite(best), active = iBest; end
elseif best > score(current) + scn.handoverDb
    active = iBest;
end
if active == 0
    active = 1;
end
changed = active ~= current;
end
