function ax = tbAxes(p)
% TBAXES  Axes of the delay-Doppler map produced with p.NDFT x p.KDFTrun.
%   ax.tau   delay grid [s] (NDFT x 1)
%   ax.dist  distance axis tau*c/2 [m] (as plotted in the paper)
%   ax.vel   velocity of each DFT column [m/s], unsorted (1 x KDFTrun)
%   ax.velOrder  column order that sorts ax.vel (for plotting)
ax.tau  = (0:p.NDFT-1)' / (p.S * p.Ts * p.NDFT);
ax.dist = ax.tau * p.c / 2;
q = 0:p.KDFTrun-1;
q = q - p.KDFTrun * (q >= p.KDFTrun/2);
ax.vel = q / (p.fc * p.T * p.KDFTrun) * p.c / 2;
[~, ax.velOrder] = sort(ax.vel);
end
