classdef Test_Explorer < matlab.unittest.TestCase
% TEST_EXPLORER  Validation of the explorer.

    properties (TestParameter)
        preset = struct('paper', 'paper', 'calibrated', 'calibrated');
        seed   = struct('seed11', 11, 'seed2025', 2025, 'seed777', 777);
    end

    methods (TestClassSetup)
        function addPaths(testCase)
            root = fileparts(fileparts(mfilename('fullpath')));
            import matlab.unittest.fixtures.PathFixture
            testCase.applyFixture(PathFixture(fullfile(root, 'paper_model')));
            testCase.applyFixture(PathFixture(fullfile(root, 'explorer')));
            testCase.applyFixture(PathFixture(fullfile(root, 'explorer', 'Core')));
            testCase.applyFixture(PathFixture(fullfile(root, 'explorer', 'Components')));
        end
    end

    %% Explorer against the paper model
    methods (Test, TestTags = {'Consistency'})
        function testEngineEqualsPaperModel(testCase, preset, seed)
            p = tbDefaultParams(preset);
            psiGrid = -45:p.sweepStep:45;
            a = runTrial(p, psiGrid, seed, false);
            b = tbSimulate(p, psiGrid, seed);
            testCase.verifyEqual(b.psiHat, a.psiHat);
            testCase.verifyEqual(b.dHat, a.dHat, AbsTol = 1e-12);
            testCase.verifyEqual(b.vHat, a.vHat, AbsTol = 1e-12);
            testCase.verifyEqual(b.xHat, a.xHat, AbsTol = 1e-12);
            testCase.verifyEqual(b.Pave, a.Pave, RelTol = 1e-12);
        end

        function testTracedMapEqualsPaperModelMap(testCase)
            p = tbDefaultParams('paper');
            psiGrid = -45:p.sweepStep:45;
            [~, iBroadside] = min(abs(psiGrid));
            a = runTrial(p, psiGrid, 5, true);
            b = tbSimulate(p, psiGrid, 5, struct('traceIdx', iBroadside));
            testCase.verifyEqual(b.trace.zPow, a.mapBroadside, RelTol = 1e-12);
        end

        function testTraceChoiceDoesNotChangeEstimates(testCase)
            p = tbDefaultParams('calibrated');
            psiGrid = -45:p.sweepStep:45;
            b1 = tbSimulate(p, psiGrid, 9, struct('traceIdx', 1));
            b2 = tbSimulate(p, psiGrid, 9, struct('traceIdx', numel(psiGrid)));
            testCase.verifyEqual(b2.Pave, b1.Pave);
            testCase.verifyEqual(b2.psiHat, b1.psiHat);
        end

        function testMovedUeEqualsPaperModel(testCase)
            p = tbSet(tbDefaultParams('paper'), 'ueX', 4);
            p = tbSet(p, 'vUE', 3);
            psiGrid = -45:p.sweepStep:45;
            a = runTrial(p, psiGrid, 21, false);
            b = tbSimulate(p, psiGrid, 21);
            testCase.verifyEqual(b.psiHat, a.psiHat);
            testCase.verifyEqual(b.dHat, a.dHat, AbsTol = 1e-12);
            testCase.verifyEqual(b.vHat, a.vHat, AbsTol = 1e-12);
        end
    end

    methods (Test, TestTags = {'Consistency', 'Slow'})
        function testEngineEqualsPaperModelWithPaperDopplerDft(testCase)
            p = tbSet(tbDefaultParams('paper'), 'KDFTrun', 4793);
            psiGrid = -45:p.sweepStep:45;
            a = runTrial(p, psiGrid, 2025, false);
            b = tbSimulate(p, psiGrid, 2025);
            testCase.verifyEqual(b.psiHat, a.psiHat);
            testCase.verifyEqual(b.dHat, a.dHat, AbsTol = 1e-12);
            testCase.verifyEqual(b.vHat, a.vHat, AbsTol = 1e-12);
        end
    end

    %% Stage B2: Monte Carlo, beam patterns, export
    methods (Test, TestTags = {'Consistency'})
        function testRunManyEqualsMonteCarloPoint(testCase, preset)
            p = tbDefaultParams(preset);
            psiGrid = -45:p.sweepStep:45;
            r = tbRunMany(p, psiGrid, 5, 2025, false);
            testCase.verifyEqual(r.mae, monteCarloPoint(p, psiGrid, 5, 2025), AbsTol = 1e-12);
        end

        function testSweepPointEqualsPaperModel(testCase)
            % Fig. 7 point "step 3 deg", as main_paper computes it
            p = tbDefaultParams('calibrated');
            mc = tbMonteCarloSweep(p, 'fig7', [3 1.5], 4, 2025);
            pPoint = p; pPoint.sweepStep = 3;
            testCase.verifyEqual(mc.mae(1, :), monteCarloPoint(pPoint, -45:3:45, 4, 2025), AbsTol = 1e-12);
            testCase.verifyEqual(mc.paperMae(1, 2), 3.05);
            testCase.verifyEqual(mc.done, 2);
        end

        function testBeamPatternEqualsRisBeamGain(testCase)
            p = tbSet(tbDefaultParams('paper'), 'ueX', 3);
            steer = [-20 -3 0 7.5 13];
            for model = {'eq1', 'footnote2'}
                q = p; q.risModel = model{1};
                ref = arrayfun(@(s) abs(risBeamGain(q, q.psiTrue, s))^2, steer);
                testCase.verifyEqual(tbBeamPattern(q, steer, model{1}, 0), ref, RelTol = 1e-12);
            end
        end
    end

    methods (Test, TestTags = {'Unit'})
        function testPaperCurvesComeFromPaperModel(testCase)
            pv = paperFigureValues();
            c = tbPaperCurve('fig8');
            testCase.verifyEqual(c.values, pv.NazList);
            testCase.verifyEqual(c.mae(:, 2).', pv.fig8Angle);
            testCase.verifyError(@() tbPaperCurve('fig9'), 'tbPaperCurve:figId');
        end

        function testPhaseErrorPatternFormula(testCase)
            % E|G|^2 = |G0|^2 exp(-s^2) + N (1 - exp(-s^2)): aligned beam and far sidelobe
            p = tbDefaultParams('paper');
            s2 = deg2rad(60)^2;
            N = p.Naz * p.Nel;
            testCase.verifyEqual(tbBeamPattern(p, 0, 'eq1', 60), N^2*exp(-s2) + N*(1 - exp(-s2)), RelTol = 1e-12);
            testCase.verifyEqual(tbBeamPattern(p, 0, 'eq1', 0), N^2, RelTol = 1e-12);
        end

        function testExportFilesFollowTheBridgeContract(testCase)
            folder = string(tempname);
            testCase.addTeardown(@() rmdir(folder, 's'));
            p = tbDefaultParams('paper');
            res = tbSimulate(p, -45:p.sweepStep:45, 2025);
            files = tbExport('run', struct('res', res, 'p', p, 'seed', 2025), char(folder), 'test');
            testCase.verifyEqual(numel(files), 4);
            msg = jsondecode(fileread(files{end}));
            testCase.verifyEqual(msg.type, 'run_result');
            testCase.verifyEqual(msg.schema_version, 1);
            testCase.verifyTrue(all(isfield(msg, {'run_id', 'params', 'truth', 'sweep', 'estimate', 'error', 'range_profile'})));
            testCase.verifyEqual(msg.estimate.distance_m, res.dHat, AbsTol = 1e-9);
            % the DFT peak of the aligned beam corresponds to the RIS path power of the link budget
            testCase.verifyEqual(max(msg.range_profile.power_dBm), tbLinkBudget(p).ris_dBm, AbsTol = 0.5);

            mc = tbMonteCarloSweep(p, 'fig6', [10 20], 2, 2025);
            files = tbExport('mc', mc, char(folder), 'test');
            msgs = jsondecode(fileread(files{end}));
            testCase.verifyEqual(numel(msgs), 2);
            testCase.verifyEqual(msgs(1).type, 'mc_summary');
            testCase.verifyEqual(msgs(2).sweep_variable, 'P_dBm');
            testCase.verifyEqual(msgs(2).mae.aod_deg, mc.mae(2, 2), AbsTol = 1e-12);
        end
    end

    %% Core functions
    methods (Test, TestTags = {'Unit'})
        function testPresetsComeFromPaperModel(testCase)
            p = tbDefaultParams('paper');
            ref = paperParameters();
            testCase.verifyEqual(rmfield(p, 'KDFTrun'), rmfield(ref, 'KDFTrun'));
            testCase.verifyEqual(p.KDFTrun, 128);
            c = tbDefaultParams('calibrated');
            testCase.verifyEqual(c.risModel, 'footnote2');
            testCase.verifyEqual(c.elemPhaseErrDeg, 60);
            testCase.verifyEqual(c.pointingErrDeg, 2.5);
        end

        function testUnknownPresetErrors(testCase)
            testCase.verifyError(@() tbDefaultParams('other'), 'tbDefaultParams:preset');
        end

        function testDefaultGeometry(testCase)
            [p, g] = tbGeometry(paperParameters());
            testCase.verifyEqual(p.psiTrue, 0, AbsTol = 1e-12);
            testCase.verifyEqual(g.d0, 13.38, AbsTol = 1e-12);
            testCase.verifyTrue(g.inSweep && g.inRange);
            testCase.verifyEmpty(g.warnings);
        end

        function testGeometryInvertsEquation7(testCase)
            % a UE moved to x = 5 m: the AoD from tbGeometry, put into Eq. (7) (localizeUE) with the
            % true distance, must return the UE position
            p = tbSet(tbDefaultParams('paper'), 'ueX', 5);
            testCase.verifyEqual(p.psiTrue, atan2d(5, 13.38), AbsTol = 1e-12);
            x = localizeUE(p, norm(p.xRIS - p.xUE), p.psiTrue);
            testCase.verifyEqual(x, p.xUE, AbsTol = 1e-12);
        end

        function testGeometryWarnsOutsideSweep(testCase)
            [~, g] = tbGeometry(tbSet(tbDefaultParams('paper'), 'ueX', 15));   % AoD 48 deg
            testCase.verifyFalse(g.inSweep);
            testCase.verifyNotEmpty(g.warnings);
        end

        function testLinkBudgetGap(testCase)
            % 11.85 dB with Table I
            b = tbLinkBudget(tbDefaultParams('paper'));
            testCase.verifyEqual(b.gap_dB, 11.85, AbsTol = 0.01);
            testCase.verifyEqual(b.dmax_m, 26.2, AbsTol = 0.05);
            testCase.verifyEqual(b.phaseLoss_dB, 0);
        end

        function testPhaseLossOfCalibratedModel(testCase)
            % Expected loss: exp(-(pi/3)^2) = -4.8 dB
            b = tbLinkBudget(tbDefaultParams('calibrated'));
            testCase.verifyEqual(b.phaseLoss_dB, 10*log10(exp(-(pi/3)^2)), AbsTol = 1e-12);
        end

        function testSetAndGetRoundTrip(testCase)
            p = tbDefaultParams('paper');
            spec = tbParamSpec();
            for s = spec
                v = tbGet(p, s.field);
                testCase.verifyGreaterThanOrEqual(v * s.scale, s.min, s.field);
                testCase.verifyLessThanOrEqual(v * s.scale, s.max, s.field);
                testCase.verifyEqual(tbGet(tbSet(p, s.field, v), s.field), v, s.field);
            end
        end

        function testPresetNameDetection(testCase)
            p = tbDefaultParams('paper');
            testCase.verifyEqual(tbPresetName(p), 'paper');
            testCase.verifyEqual(tbPresetName(tbDefaultParams('calibrated')), 'calibrated');
            p2 = tbSet(p, 'PtdBm', 10);
            testCase.verifyEqual(tbPresetName(p2), 'custom');
            % a value typed in the UI (1.78 ns / 1e9) still counts as the paper value
            testCase.verifyEqual(tbPresetName(tbSet(p, 'tauRB', 1.78 / 1e9)), 'paper');
        end

        function testCancelStopsTheRun(testCase)
            p = tbDefaultParams('paper');
            out = tbSimulate(p, -45:p.sweepStep:45, 1, struct('progressFcn', @(m, M) m >= 3));
            testCase.verifyTrue(out.cancelled);
            testCase.verifyFalse(isfield(out, 'psiHat'));
        end
    end

    %% The application (opens a hidden window)
    methods (Test, TestTags = {'App'})
        function testAppRunMatchesPaperModel(testCase)
            app = ExplorerApp('Visible', 'off');
            testCase.addTeardown(@() delete(app));
            app.runSingle();
            a = runTrial(app.P, -45:app.P.sweepStep:45, app.Seed, false);
            testCase.verifyEqual(app.Result.psiHat, a.psiHat);
            testCase.verifyEqual(app.Result.dHat, a.dHat, AbsTol = 1e-12);
            testCase.verifyTrue(app.isResultCurrent());
        end

        function testAppAllTabsDraw(testCase)
            app = ExplorerApp('Visible', 'off');
            testCase.addTeardown(@() delete(app));
            app.applyPreset('calibrated');
            app.setParam('ueX', 4);
            app.setParam('vUE', 2);
            app.runSingle();
            app.setTraceAngle(10);
            testCase.verifyEqual(app.Result.trace.psi, 10.5);     % grid -45:1.5:45, nearest to 10
            h = app.Tabs.algorithm;
            for i = 1:numel(h.list.Items)
                h.list.Value = i;
                h.list.ValueChangedFcn(h.list, []);
            end
            testCase.verifyNotEmpty(app.Tabs.overview.table.Data);
            testCase.verifyNotEmpty(app.Tabs.parameters.results.Data);
        end

        function testAppMonteCarloExperimentsExport(testCase)
            folder = string(tempname);
            testCase.addTeardown(@() rmdir(folder, 's'));
            app = ExplorerApp('Visible', 'off');
            testCase.addTeardown(@() delete(app));
            app.runSingle();
            app.runMonteCarlo('fig7', [1.5 3], 3, 2025, false);
            testCase.verifyNumElements(app.McRuns, 1);
            pPoint = app.P; pPoint.sweepStep = 3;
            testCase.verifyEqual(app.McRuns{1}.mae(2, :), monteCarloPoint(pPoint, -45:3:45, 3, 2025), AbsTol = 1e-12);
            app.runExperiment(struct('h1', true, 'h2Deg', 60, 'h3Deg', 2.5), 3, 2025, false);
            testCase.verifyEqual(numel(app.ExpResult.names), 5);   % paper, H1, H2, H3, all selected
            testCase.verifyEqual(app.ExpResult.paperAngle, 2.60);  % Fig. 6 at 20 dBm
            testCase.verifyNotEmpty(app.exportResults('run', char(folder)));
            testCase.verifyNotEmpty(app.exportResults('mc', char(folder)));
            testCase.verifyNotEmpty(app.exportResults('figs', char(folder)));
        end

        function testAppMarksStaleResults(testCase)
            app = ExplorerApp('Visible', 'off');
            testCase.addTeardown(@() delete(app));
            app.runSingle();
            app.setParam('PtdBm', 5);
            testCase.verifyFalse(app.isResultCurrent());
            testCase.verifyEqual(tbPresetName(app.P), 'custom');
            app.applyPreset('paper');
            testCase.verifyTrue(app.isResultCurrent());
        end
    end
end
