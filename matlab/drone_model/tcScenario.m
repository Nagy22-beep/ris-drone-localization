function scn = tcScenario(risSize, model, beamModel)
% TCSCENARIO  Warehouse scenario with several panels.
%   scn = tcScenario('16x16' | '16x4', 'paper' | 'calibrated', 'footnote2' | 'eq1')
if nargin < 1, risSize = '16x16'; end
if nargin < 2, model = 'paper'; end
if nargin < 3, beamModel = 'footnote2'; end

p = paperParameters();
switch model
    case 'paper'
    case 'calibrated'
        p = calibratedParameters(p);
    otherwise
        error('tcScenario:model', 'Unknown model "%s".', model);
end
assert(any(strcmp(beamModel, {'footnote2', 'eq1'})), 'tcScenario:beam', 'Unknown beam model "%s".', beamModel);
p.risModel = beamModel;   % the calibrated impairments (phase, pointing) are kept
p.KDFTrun = 128;     % same estimates as 4793 (Test_PaperModel), 37 times faster

% Sweep steps: azimuth as in the paper (1.5 deg, about half the 3-dB width of 16 elements);
% elevation about half the 3-dB width as well.
switch risSize
    case '16x16'
        p.Naz = 16; p.Nel = 16; scn.elStep = 1.5;
    case '16x4'
        p.Naz = 16; p.Nel = 4;  scn.elStep = 6;
    otherwise
        error('tcScenario:ris', 'Unknown RIS size "%s".', risSize);
end
scn.p       = p;
scn.risSize = risSize;
scn.model   = model;
scn.beamModel = beamModel;
scn.azStep  = p.sweepStep;

scn.room = [30 20 8];                      % warehouse length, width, height [m]
h = 4; m = 0.3;                            % panel height and distance from the walls [m]
pos = {[m; m; h], [30-m; m; h], [m; 20-m; h], [30-m; 20-m; h]};
nrm = {[1; 1; 0], [-1; 1; 0], [1; -1; 0], [-1; -1; 0]};
names = {'RIS 1 (SW)', 'RIS 2 (SE)', 'RIS 3 (NW)', 'RIS 4 (NE)'};
for i = 1:4
    scn.panels(i).name   = names{i};
    scn.panels(i).pos    = pos{i};
    scn.panels(i).normal = nrm{i} / norm(nrm{i});
    scn.panels(i).R      = tcPanelFrame(nrm{i});
end

scn.frameTime = p.K * p.T;                 % one beam = one frame [s]
scn.azLim = 45;  scn.elLim = 30;           % sweep limits [deg]
scn.dmin  = 1;
scn.dmax  = p.c/(2*p.S*p.Ts) - p.tauRB*p.c/2;   % RIS peak must stay on the distance axis
scn.win   = [7 5];                         % beam window: azimuth x elevation beams
scn.speed = 3;                             % drone speed [m/s]
scn.duration = 25;                         % flight time after the acquisition [s]
scn.handoverDb = 3;                        % hysteresis of the panel selection [dB]
scn.kf.accelStd = 1;                       % process noise of the constant-velocity model [m/s^2]
scn.kf.useVr = true;                       % use the radial velocity estimate (EKF update)
scn.kf.gate = 16.27;                       % chi-square (3 dof, 99.9 %) gate of the position update
scn.measStd = [];                          % filled by tcMeasurementStd
end
