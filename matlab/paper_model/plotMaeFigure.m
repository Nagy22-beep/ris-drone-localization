function fig = plotMaeFigure(x, mae, pDist, pAngle, pPos, xText, titleText)
% Figs. 6-8 layout: distance and position MAE on the left axis, angle on the right.
fig = figure('Name', titleText);
yyaxis left;
plot(x, mae(:,1), 'o-', 'LineWidth', 1.2); hold on;
plot(x, mae(:,3), 'x:', 'LineWidth', 1.2);
plot(x, pDist, 'o', 'Color', [0.6 0.6 0.6]);
plot(x, pPos, 'x', 'Color', [0.6 0.6 0.6]);
ylabel('MAE [m]');
yyaxis right;
plot(x, mae(:,2), 's--', 'LineWidth', 1.2); hold on;
plot(x, pAngle, 's', 'Color', [0.6 0.6 0.6]);
ylabel('MAE [deg]');
xlabel(xText);
title(titleText);
legend({'Distance', 'Position', 'Distance (paper)', 'Position (paper)', ...
    'Angle', 'Angle (paper)'}, 'Location', 'best');
grid on;
end
