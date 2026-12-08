classdef ExplorerApp < handle
% EXPLORERAPP  Interactive MATLAB application for the RIS-enabled FMCW
% self-localization reproduction.
%   app = ExplorerApp;                    open the application
%   app = ExplorerApp('Visible', 'off');  hidden window (automated tests)

    properties
        UIFigure
        TabGroup
        P
        Seed       = 2025
        Result     = []
        ResultP    = []
        ResultSeed = []
        TraceAngle = []
        McRuns     = {}
        ExpResult  = []
        Tabs       = struct()
        RootDir
        Busy       = false
    end

    properties (Constant)
        Version = '1.0'
    end

    methods
        function app = ExplorerApp(varargin)
            opts = struct('Visible', 'on');
            for i = 1:2:numel(varargin)
                opts.(varargin{i}) = varargin{i+1};
            end
            app.RootDir = fileparts(mfilename('fullpath'));
            addpath(fullfile(app.RootDir, 'Core'), fullfile(app.RootDir, 'Components'), ...
                fullfile(fileparts(app.RootDir), 'paper_model'));

            app.P = tbDefaultParams('paper');
            app.buildUI(opts.Visible);
            app.refresh();
        end

        function delete(app)
            if ~isempty(app.UIFigure) && isvalid(app.UIFigure)
                delete(app.UIFigure);
            end
        end

        %% ---- state changes (called by the tabs and by the tests) ----
        function setParam(app, field, value)
            app.P = tbSet(app.P, field, value);
            app.refresh();
        end

        function applyPreset(app, name)
            kdft = app.P.KDFTrun;
            noiseOn = app.P.noiseOn;
            app.P = tbDefaultParams(name);
            app.P.KDFTrun = kdft;          % run options are kept
            app.P.noiseOn = noiseOn;
            app.refresh();
        end

        function setSeed(app, seed)
            app.Seed = round(seed);
            app.refresh();
        end

        function setTraceAngle(app, angleDeg)
            % Show another beam: same parameters and seed, so the run is repeated and gives exactly the
            % same estimates.
            app.TraceAngle = angleDeg;
            if ~isempty(app.Result)
                app.runSingle(app.ResultP, app.ResultSeed);
            end
        end

        function runSingle(app, p, seed)
            % One measurement with the current (or given) parameters and seed.
            if nargin < 2, p = app.P; end
            if nargin < 3, seed = app.Seed; end
            if app.Busy, return; end
            app.Busy = true;
            cleanup = onCleanup(@() app.clearBusy());

            psiGrid = -45:p.sweepStep:45;
            opts = struct();
            if ~isempty(app.TraceAngle)
                [~, opts.traceIdx] = min(abs(psiGrid - app.TraceAngle));
            end
            dlg = [];
            if logical(app.UIFigure.Visible)
                dlg = uiprogressdlg(app.UIFigure, 'Title', 'Running one measurement', ...
                    'Message', sprintf('Sweeping %d RIS beams ...', numel(psiGrid)), 'Cancelable', 'on');
                opts.progressFcn = @(m, M) app.progress(dlg, m, M);
            end
            res = tbSimulate(p, psiGrid, seed, opts);
            if ~isempty(dlg) && isvalid(dlg)
                close(dlg);
            end
            if res.cancelled
                return
            end
            app.Result = res;
            app.ResultP = p;
            app.ResultSeed = seed;
            app.refresh();
        end

        function runMonteCarlo(app, figId, values, numRuns, baseSeed, useParallel)
            % One of the paper's Monte Carlo figures with the current parameters as the base.
            if app.Busy, return; end
            app.Busy = true;
            cleanup = onCleanup(@() app.clearBusy());
            opts = struct('useParallel', logical(useParallel));
            dlg = [];
            t0 = tic;
            if logical(app.UIFigure.Visible)
                msg = sprintf('%d points x %d runs', numel(values), numRuns);
                if useParallel
                    msg = [msg ' (starting the parallel pool may take a moment)'];
                end
                dlg = uiprogressdlg(app.UIFigure, 'Title', 'Monte Carlo', 'Message', msg, ...
                    'Cancelable', 'on', 'CancelText', 'Stop after this point');
                opts.progressFcn = @(i, n, ~) app.progress(dlg, i, n, ...
                    sprintf('Point %d of %d done (%.0f s)', i, n, toc(t0)));
            end
            mc = tbMonteCarloSweep(app.P, figId, values, round(numRuns), round(baseSeed), opts);
            mc.seconds = toc(t0);
            if ~isempty(dlg) && isvalid(dlg)
                close(dlg);
            end
            if mc.done > 0
                app.McRuns{end+1} = mc;
            end
            app.refresh();
        end

        function clearMonteCarlo(app)
            app.McRuns = {};
            app.refresh();
        end

        function runExperiment(app, cfg, numRuns, baseSeed, useParallel)
            % Paper model versus at the current operating point. cfg.h1 (logical), cfg.h2Deg, cfg.h3Deg
            % (0 = not selected)
            if app.Busy, return; end
            app.Busy = true;
            cleanup = onCleanup(@() app.clearBusy());
            base = app.P;
            base.risModel = 'eq1';
            base.elemPhaseErrDeg = 0;
            base.pointingErrDeg = 0;
            confs = {'Paper model', base};
            allSel = base;
            if cfg.h1
                c = base; c.risModel = 'footnote2';
                confs(end+1, :) = {'H1: one-way beam', c};
                allSel.risModel = 'footnote2';
            end
            if cfg.h2Deg > 0
                c = base; c.elemPhaseErrDeg = cfg.h2Deg;
                confs(end+1, :) = {sprintf('H2: phase %g%c', cfg.h2Deg, char(176)), c};
                allSel.elemPhaseErrDeg = cfg.h2Deg;
            end
            if cfg.h3Deg > 0
                c = base; c.pointingErrDeg = cfg.h3Deg;
                confs(end+1, :) = {sprintf('H3: pointing %g%c', cfg.h3Deg, char(176)), c};
                allSel.pointingErrDeg = cfg.h3Deg;
            end
            if size(confs, 1) > 2
                confs(end+1, :) = {'All selected', allSel};
            end

            k = size(confs, 1);
            dlg = [];
            if logical(app.UIFigure.Visible)
                dlg = uiprogressdlg(app.UIFigure, 'Title', 'Experiments', ...
                    'Message', sprintf('%d configurations x %d runs', k, numRuns), ...
                    'Cancelable', 'on', 'CancelText', 'Stop after this configuration');
            end
            e.names = {};
            e.mae = zeros(0, 3);
            e.psiErr = {};
            for i = 1:k
                pc = confs{i, 2};
                r = tbRunMany(pc, -45:pc.sweepStep:45, round(numRuns), round(baseSeed), logical(useParallel));
                e.names{end+1} = confs{i, 1};
                e.mae(end+1, :) = r.mae;
                e.psiErr{end+1} = r.psiHat - pc.psiTrue;
                if ~isempty(dlg) && app.progress(dlg, i, k, sprintf('%s done', confs{i, 1}))
                    break
                end
            end
            if ~isempty(dlg) && isvalid(dlg)
                close(dlg);
            end
            pv = paperFigureValues();
            j = find(pv.PtList == base.PtdBm, 1);
            e.paperAngle = NaN;
            e.paperPos = NaN;
            if ~isempty(j)
                e.paperAngle = pv.fig6Angle(j);
                e.paperPos = pv.fig6Pos(j);
            end
            e.p = base;
            e.numRuns = round(numRuns);
            e.baseSeed = round(baseSeed);
            app.ExpResult = e;
            app.refresh();
        end

        function files = exportResults(app, kind, folder)
            % kind: 'run' (last measurement), 'mc' (kept Monte Carlo runs), 'figs' (all plots)
            stamp = char(datetime('now', 'Format', 'yyyyMMdd_HHmmss'));
            files = {};
            switch kind
                case 'run'
                    if ~isempty(app.Result)
                        files = tbExport('run', struct('res', app.Result, 'p', app.ResultP, 'seed', app.ResultSeed), folder, stamp);
                    end
                case 'mc'
                    for k = 1:numel(app.McRuns)
                        files = [files, tbExport('mc', app.McRuns{k}, folder, sprintf('%s_%02d', stamp, k))]; % #ok<AGROW>
                    end
                case 'figs'
                    if ~exist(folder, 'dir'), mkdir(folder); end
                    axs = findall(app.UIFigure, 'Type', 'axes');
                    for k = 1:numel(axs)
                        if isempty(axs(k).Children), continue; end
                        tab = ancestor(axs(k), 'uitab');
                        name = sprintf('%s_%s_%02d.png', stamp, regexprep(tab.Title, '\W', ''), k);
                        f = fullfile(folder, name);
                        exportgraphics(axs(k), f, 'Resolution', 200);
                        files{end+1} = f; % #ok<AGROW>
                    end
                otherwise
                    error('ExplorerApp:export', 'Unknown export kind "%s".', kind);
            end
        end

        function tf = isResultCurrent(app)
            tf = ~isempty(app.Result) && isequal(app.ResultP, app.P) && isequal(app.ResultSeed, app.Seed);
        end

        function refresh(app)
            % Redraw every tab from the app state.
            names = fieldnames(app.Tabs);
            for i = 1:numel(names)
                app.Tabs.(names{i}).update();
            end
            drawnow limitrate;
        end
    end

    methods (Access = private)
        function buildUI(app, visible)
            app.UIFigure = uifigure('Name', 'RIS-Enabled Self-Localization with FMCW radar: explorer', ...
                'Position', [60 60 1400 860], 'Visible', 'off');
            app.UIFigure.CloseRequestFcn = @(~, ~) app.delete();
            g = uigridlayout(app.UIFigure, [1 1], 'Padding', [0 0 0 0]);
            app.TabGroup = uitabgroup(g);

            app.Tabs.overview   = overviewTab(app,   uitab(app.TabGroup, 'Title', 'Overview'));
            app.Tabs.parameters = parametersTab(app, uitab(app.TabGroup, 'Title', 'Parameters'));
            app.Tabs.signals    = signalsTab(app,    uitab(app.TabGroup, 'Title', 'Signals'));
            app.Tabs.algorithm  = algorithmTab(app,  uitab(app.TabGroup, 'Title', 'Algorithm'));
            app.Tabs.performance = performanceTab(app, uitab(app.TabGroup, 'Title', 'Performance'));
            app.Tabs.experiments = experimentsTab(app, uitab(app.TabGroup, 'Title', 'Experiments'));
            app.Tabs.export      = exportTab(app,      uitab(app.TabGroup, 'Title', 'Export'));

            app.UIFigure.Visible = visible;
        end

        function stop = progress(~, dlg, m, M, msg)
            stop = false;
            if nargin < 5
                msg = sprintf('Beam %d of %d', m, M);
            end
            if isvalid(dlg)
                dlg.Value = m / M;
                dlg.Message = msg;
                stop = dlg.CancelRequested;
            end
        end

        function clearBusy(app)
            app.Busy = false;
        end
    end
end
