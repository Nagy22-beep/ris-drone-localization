function grid = tcWindowGrid(scn, psiC, epslC)
% TCWINDOWGRID  Beam window of scn.win(1) x scn.win(2) beams on the sweep grid
% (multiples of the steps), centred on the beam nearest to (psiC, epslC) and shifted to
% stay inside the sweep limits.
az = axisValues(psiC, scn.azStep, scn.win(1), scn.azLim);
el = axisValues(epslC, scn.elStep, scn.win(2), scn.elLim);
[AZ, EL] = meshgrid(az, el);
grid = [AZ(:), EL(:)];
end

function v = axisValues(c, step, n, lim)
nMax = floor(lim/step);                 % grid index of the limit
i0 = round(c/step);
i0 = max(-nMax, min(nMax, i0));
half = floor(n/2);
idx = (i0-half):(i0-half+n-1);
if idx(1) < -nMax, idx = idx + (-nMax - idx(1)); end
if idx(end) > nMax, idx = idx - (idx(end) - nMax); end
idx = idx(idx >= -nMax & idx <= nMax);
v = idx * step;
end
