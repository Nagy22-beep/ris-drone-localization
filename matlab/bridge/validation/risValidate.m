function risValidate(numRuns, parts)
% RISVALIDATE  MATLAB side of docs/validation.md: results of the MATLAB drone model for
% the Unity tests.
%   risValidate()                  everything, 40 missions per case (about an hour with 8 workers)
%   risValidate(numRuns, parts)    parts: 'reference' or 'montecarlo'
if nargin < 1, numRuns = 40; end
if nargin < 2, parts = ["reference", "montecarlo"]; end
here = fileparts(mfilename('fullpath'));
addpath(fileparts(here));
risBridgeSetup();
if any(parts == "reference"),  write(fullfile(here, 'matlab_reference.json'), reference()); end
if any(parts == "montecarlo"), write(fullfile(here, 'matlab_montecarlo.json'), monteCarlo(numRuns)); end
end

function c = cases()
% name, RIS size, model, beam model: the cases of main_drone
c = {'16x16 one-way',             '16x16', 'paper',      'footnote2'
     '16x4 one-way',              '16x4',  'paper',      'footnote2'
     '16x16 round trip',          '16x16', 'paper',      'eq1'
     '16x16 one-way, calibrated', '16x16', 'calibrated', 'footnote2'
     '16x4 one-way, calibrated',  '16x4',  'calibrated', 'footnote2'};
end

function [scn, traj] = setup(c, baseSeed)
% as main_drone: 25 s of flight, 20 static windows for the filter
scn = tcScenario(c{2}, c{3}, c{4});
scn.duration = 25;
traj = tcTrajectory(scn);
scn.measStd = tcMeasurementStd(scn, 20, baseSeed + 100000);
end

% ------------------------------------------------------------------ number by number
function r = reference()
r.matlab = version;
scn = tcScenario('16x16', 'paper', 'footnote2');
traj = tcTrajectory(scn);

d = [5 13.38 20 25.9];
for i = 1:numel(d)
    q = scn.p; q.xUE = [0; 0; 0]; q.xRIS = [0; d(i); 0];
    [p0, p1] = pathPowers(q);
    r.budget(i) = struct('d', d(i), 'ris16x4', dbm(p0*64^2), 'ris16x16', dbm(p0*256^2), 'body', dbm(p1));
end

t = 0:1.37:24;
current = 0;
for i = 1:numel(t)
    [x, v] = traj.stateFcn(t(i));
    current = tcChoosePanel(scn, x, current);
    [dist, psi, epsl] = tcAngles(scn.panels(current), x);
    g = tcWindowGrid(scn, psi, epsl);
    r.path(i) = struct('t', t(i), 'x', x, 'v', v, 'active', current, 'd', dist, 'psi', psi, 'eps', epsl, 'first', g(1, :), 'last', g(end, :));
end

c = cases();
n = 0;
for k = 1:3                                   % noiseless windows without impairments
    s = tcScenario(c{k, 2}, c{k, 3}, c{k, 4});
    s.p.noiseOn = false;
    for t0 = [0 4 9.3 15 21.7]
        for body = [0 1]                      % with the bodies the power depends on the random path phases: estimates only
            q = s.p; q.RCS = body*s.p.RCS;
            [x, ~] = traj.stateFcn(t0);
            a = tcChoosePanel(s, x, 0);
            [~, psi, epsl] = tcAngles(s.panels(a), x);
            m = tcSweep(q, s.panels, a, tcWindowGrid(s, psi, epsl), t0, s.frameTime, traj.stateFcn, 7);
            n = n + 1;
            r.windows(n) = struct('case', k, 't', t0, 'body', body, 'active', a, 'grid', m.grid, 'Pave', m.Pave, 'tau', m.tauM, ...
                'q', m.qM, 'best', m.mBest, 'd', m.dHat, 'psi', m.psiHat, 'eps', m.epslHat, 'v', m.vHat, 'x', m.xHat);
        end
    end
end

for k = 1:4                                   % whole missions with noise: what the filter got and what it made of it
    [s, tr] = setup(c(k, :), 2025);
    m = tcRunMission(s, tr, 2025);
    a = m.acq;
    r.missions(k) = struct('case', k, 'std', [s.measStd.d s.measStd.psi s.measStd.epsl s.measStd.v], ...
        'acq', struct('active', a.active, 't', a.tHat, 'd', a.dHat, 'psi', a.psiHat, 'eps', a.epslHat, 'v', a.vHat, 'x', a.xHat), ...
        'steps', arrayfun(@step, m.steps));
    fprintf('%s: %s\n', c{k, 1}, jsonencode(m.summary));
end
end

function o = step(s)
o = struct('t', s.tStart, 'active', s.active, 'first', s.grid(1, :), 'last', s.grid(end, :), ...
    'tHat', s.tHat, 'd', s.dHat, 'psi', s.psiHat, 'eps', s.epslHat, 'v', s.vHat, 'xRaw', s.xRaw, ...
    'accepted', s.accepted, 'mahal2', s.mahal2, 'xFilt', s.xFilt, 'vFilt', s.vFilt, 'P', diag(s.Pfilt), ...
    'errRaw', s.errRaw, 'errFilt', s.errFilt);
end

% ------------------------------------------------------------------ statistics
function r = monteCarlo(numRuns)
r.matlab = version;
r.runs = numRuns;
c = cases();
for k = 1:size(c, 1)
    ck = c(k, :);
    tic;
    out = cell(numRuns, 1);
    parfor i = 1:numRuns
        seed = 2025 + 1000*(i - 1);           % run 1 is the run of main_drone
        [scn, traj] = setup(ck, seed);
        out{i} = figures(tcRunMission(scn, traj, seed), seed);
    end
    r.cases(k) = struct('name', ck{1}, 'missions', vertcat(out{:}));
    f = [r.cases(k).missions.rmseFilt];
    fprintf('%s: %d missions in %.0f s, RMSE filt median %.3f m\n', ck{1}, numRuns, toc, median(f));
end
end

function o = figures(m, seed)
s = m.summary;
st = m.steps;
e = [st.xFilt] - [st.xTrue];
eRaw = [st.xRaw] - [st.xTrue];
nees = zeros(1, numel(st));
for i = 1:numel(st), nees(i) = e(:, i).' / st(i).Pfilt(1:3, 1:3) * e(:, i); end
sd = m.scn.measStd;
o = struct('seed', seed, 'acqError', s.acqError, 'rmseRaw', s.rmseRaw, 'rmseFilt', s.rmseFilt, ...
    'heightRaw', sqrt(mean(eRaw(3, :).^2)), 'heightFilt', sqrt(mean(e(3, :).^2)), 'handovers', s.handovers, ...
    'rejected', s.rejected, 'nees', mean(nees), 'maxFilt', max([st.errFilt]), 'windows', s.cycles, ...
    'std', [sd.d sd.psi sd.epsl sd.v]);
end

% ------------------------------------------------------------------ helpers
function v = dbm(w)
v = 10*log10(w) + 30;
end

function write(file, data)
f = fopen(file, 'w');
fprintf(f, '%s\n', jsonencode(data));
fclose(f);
fprintf('%s\n', file);
end
