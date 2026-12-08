function c = tbPaperCurve(figId)
% TBPAPERCURVE  One of the paper's Monte Carlo figures (values from paperFigureValues).
%   c = tbPaperCurve('fig6' | 'fig7' | 'fig8')
%   c.field   parameter that the figure varies (field of p)
%   c.values  its values in the paper
%   c.xLabel, c.tickLabels, c.title
%   c.mae     paper MAE [distance, angle, position], one row per value
pv = paperFigureValues();
switch figId
    case 'fig6'
        c.field = 'PtdBm';     c.values = pv.PtList;
        c.xLabel = 'Tx power [dBm]';
        c.mae = [pv.fig6Dist(:), pv.fig6Angle(:), pv.fig6Pos(:)];
        c.title = 'Fig. 6: MAE vs transmit power';
    case 'fig7'
        c.field = 'sweepStep'; c.values = pv.stepList;
        c.xLabel = 'Beam sweep step [deg]';
        c.mae = [pv.fig7Dist(:), pv.fig7Angle(:), pv.fig7Pos(:)];
        c.title = 'Fig. 7: MAE vs sweep step';
    case 'fig8'
        c.field = 'Naz';       c.values = pv.NazList;
        c.xLabel = 'RIS size (N^{el} \times N^{az})';
        c.mae = [pv.fig8Dist(:), pv.fig8Angle(:), pv.fig8Pos(:)];
        c.title = 'Fig. 8: MAE vs RIS size';
    otherwise
        error('tbPaperCurve:figId', 'Unknown figure "%s" (use fig6, fig7 or fig8).', figId);
end
c.figId = figId;
c.tickLabels = arrayfun(@(v) sprintf('%g', v), c.values, 'UniformOutput', false);
if strcmp(figId, 'fig8')
    c.tickLabels = arrayfun(@(v) sprintf('4x%d', v), c.values, 'UniformOutput', false);
end
end
