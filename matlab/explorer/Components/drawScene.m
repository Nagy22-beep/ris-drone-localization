function drawScene(ax, p, res, beamAngle)
% DRAWSCENE  Top view of the scene: RIS, beam sweep, true and estimated UE.
%   drawScene(ax, p)                 geometry only
%   drawScene(ax, p, res)            plus the estimate of a run (tbSimulate output)
%   drawScene(ax, p, res, beamAngle) plus one highlighted RIS beam [deg]
if nargin < 3, res = []; end
if nargin < 4, beamAngle = []; end
c = tbColors();

cla(ax);
hold(ax, 'on');
xR = p.xRIS(1); yR = p.xRIS(2);
d0 = norm(p.xRIS - p.xUE);
L  = max(6, 0.55 * d0);                     % length of the drawn beams

% Beam sweep (every 15 deg) and the sweep limits
for a = -45:15:45
    plot(ax, xR + [0 L*sind(a)], yR - [0 L*cosd(a)], '-', 'Color', 0.5*c.cyan + 0.5, 'LineWidth', 0.8, ...
        'HandleVisibility', 'off');
end
% True line of sight UE-RIS
plot(ax, [xR p.xUE(1)], [yR p.xUE(2)], ':', 'Color', c.blue, 'LineWidth', 1.2, 'DisplayName', 'True UE-RIS line');
% Highlighted beam
if ~isempty(beamAngle)
    plot(ax, xR + [0 1.15*d0*sind(beamAngle)], yR - [0 1.15*d0*cosd(beamAngle)], '-', ...
        'Color', c.orange, 'LineWidth', 2.5, 'DisplayName', sprintf('RIS beam %.1f%c', beamAngle, char(176)));
end
% RIS (drawn wider than its true 4 cm so that it is visible)
plot(ax, xR + [-0.6 0.6], [yR yR], '-', 'Color', c.purple, 'LineWidth', 6, 'DisplayName', 'RIS');
% UE
plot(ax, p.xUE(1), p.xUE(2), 's', 'MarkerSize', 10, 'MarkerFaceColor', c.orange, ...
    'MarkerEdgeColor', 'k', 'DisplayName', 'True UE');
if ~isempty(res)
    plot(ax, res.xHat(1), res.xHat(2), 'x', 'MarkerSize', 14, 'LineWidth', 2.5, 'Color', c.red, ...
        'DisplayName', sprintf('Estimated UE (error %.2f m)', res.errors.position));
end
hold(ax, 'off');

xl = max([12, abs(p.xUE(1)) + 3, abs(xR) + 3]);
xlim(ax, [-xl xl]);
ylim(ax, [min(-2, p.xUE(2) - 2), yR + 2.5]);
axis(ax, 'equal');
grid(ax, 'on'); box(ax, 'on');
xlabel(ax, 'x [m]'); ylabel(ax, 'y [m]');
title(ax, sprintf('Scene (top view): d_0 = %.2f m, true AoD = %.1f%c', d0, p.psiTrue, char(176)));
legend(ax, 'Location', 'southoutside', 'NumColumns', 3, 'Box', 'off');
end
