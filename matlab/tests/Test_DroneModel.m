classdef Test_DroneModel < matlab.unittest.TestCase
% TEST_DRONEMODEL  Tests of the drone model.

    properties (TestParameter)
        preset = struct('paper', 'paper', 'calibrated', 'calibrated');
        seed   = struct('seed11', 11, 'seed2025', 2025);
        model  = struct('eq1', 'eq1', 'footnote2', 'footnote2');
    end

    methods (TestClassSetup)
        function addPaths(testCase)
            root = fileparts(fileparts(mfilename('fullpath')));
            import matlab.unittest.fixtures.PathFixture
            testCase.applyFixture(PathFixture(fullfile(root, 'paper_model')));
            testCase.applyFixture(PathFixture(fullfile(root, 'drone_model')));
        end
    end

    %% Consistency with the paper model
    methods (Test, TestTags = {'Consistency'})
        function testStaticSweepEqualsPaperModel(testCase, preset, seed)
            p = paperParameters();
            if strcmp(preset, 'calibrated'), p = calibratedParameters(p); end
            p.KDFTrun = 128;
            panel.pos = p.xRIS;
            panel.R = tcPanelFrame([0; -1; 0]);
            g = (-45:p.sweepStep:45).';
            st = @(t) deal([0; 0; 0], [0; 0; 0]);
            a = runTrial(p, g.', seed, false);
            b = tcSweep(p, panel, 1, [g, zeros(size(g))], 0, p.K*p.T, st, seed);
            testCase.verifyEqual(b.psiHat, a.psiHat);
            testCase.verifyEqual(b.dHat, a.dHat, AbsTol = 1e-12);
            testCase.verifyEqual(b.vHat, a.vHat, AbsTol = 1e-12);
            testCase.verifyEqual(b.xHat, a.xHat, AbsTol = 1e-12);
            testCase.verifyEqual(b.Pave, a.Pave, RelTol = 1e-12);
        end

        function testBeamGainEqualsPaperModelWithoutElevation(testCase, model)
            p = paperParameters();
            p.risModel = model;
            steer = [-30 -4.5 0 12 41];
            for s = steer
                testCase.verifyEqual(tcBeamGain(p, 7.5, 0, s, 0), risBeamGain(p, 7.5, s), AbsTol = 1e-9);
            end
        end

        function testLocalizeEqualsLocalizeUE(testCase)
            p = paperParameters();
            panel.pos = p.xRIS;
            panel.R = tcPanelFrame([0; -1; 0]);
            testCase.verifyEqual(panel.R, eye(3), AbsTol = 1e-15);
            testCase.verifyEqual(tcLocalize(panel, 13.2, -6, 0), localizeUE(p, 13.2, -6), AbsTol = 1e-12);
        end
    end

    %% Geometry, beams and grids
    methods (Test, TestTags = {'Unit'})
        function testGeometryRoundTripAllPanels(testCase)
            scn = tcScenario('16x16', 'paper');
            rs = RandStream('twister', 'Seed', 1);
            for i = 1:numel(scn.panels)
                for k = 1:20
                    x = [3 + 24*rand(rs); 3 + 14*rand(rs); 1.5 + 4.5*rand(rs)];
                    [d, psi, epsl] = tcAngles(scn.panels(i), x);
                    testCase.verifyEqual(tcLocalize(scn.panels(i), d, psi, epsl), x, AbsTol = 1e-9);
                end
            end
        end

        function testAlignedTwoDimensionalBeamGain(testCase)
            p = paperParameters();
            p.Nel = 16;
            testCase.verifyEqual(abs(tcBeamGain(p, 10, -12, 10, -12)), 256, AbsTol = 1e-9);
        end

        function testRoundTripBeamHasGratingLobe(testCase)
            % Eq. (1) with lambda/2 spacing, true AoD -24.7 deg -> equal lobe near +35.6 deg
            p = paperParameters();
            p.risModel = 'eq1';
            lobe = asind(sind(-24.7) + 1);
            testCase.verifyGreaterThan(abs(tcBeamGain(p, -24.7, 0, lobe, 0)), 0.99*64);
            p.risModel = 'footnote2';
            testCase.verifyLessThan(abs(tcBeamGain(p, -24.7, 0, lobe, 0)), 0.3*64);
        end

        function testWindowStaysInsideTheSweep(testCase)
            scn = tcScenario('16x16', 'paper');
            g = tcWindowGrid(scn, 44.9, -29.9);
            testCase.verifySize(g, [prod(scn.win) 2]);
            testCase.verifyLessThanOrEqual(max(abs(g(:, 1))), scn.azLim);
            testCase.verifyLessThanOrEqual(max(abs(g(:, 2))), scn.elLim);
            testCase.verifyEqual(mod(g(:, 1), scn.azStep), zeros(size(g, 1), 1), AbsTol = 1e-9);
        end

        function testPanelChoiceHysteresis(testCase)
            scn = tcScenario('16x16', 'paper');
            x = [15; 10; 3.5];                      % centre: all four panels at the same distance
            first = tcChoosePanel(scn, x, 0);
            [again, changed] = tcChoosePanel(scn, x + [0.5; 0.3; 0], first);
            testCase.verifyEqual(again, first);     % a slightly better panel does not trigger a handover
            testCase.verifyFalse(changed);
            [near, changed] = tcChoosePanel(scn, [26; 16; 3.5], first);   % close to panel 4
            testCase.verifyEqual(near, 4);
            testCase.verifyEqual(changed, first ~= 4);
        end

        function testNoiselessMovingDrone(testCase)
            % Without noise the estimate at the best beam lies within the distance grid and
            % one beam step of the truth at that time
            scn = tcScenario('16x16', 'paper');
            scn.p.noiseOn = false;
            traj = tcTrajectory(scn);
            [x, ~] = traj.stateFcn(4);
            active = tcChoosePanel(scn, x, 0);
            [~, psi, epsl] = tcAngles(scn.panels(active), x);
            m = tcSweep(scn.p, scn.panels, active, tcWindowGrid(scn, psi, epsl), 4, scn.frameTime, traj.stateFcn, 7);
            testCase.verifyLessThan(abs(m.dHat - m.truth.d), 0.03);
            testCase.verifyLessThanOrEqual(abs(m.psiHat - m.truth.psi), scn.azStep);
            testCase.verifyLessThanOrEqual(abs(m.epslHat - m.truth.epsl), scn.elStep);
            testCase.verifyLessThan(abs(m.vHat - m.truth.vr), scn.p.c/(2*scn.p.fc*scn.p.T*scn.p.KDFTrun));
        end

        function testKalmanReducesError(testCase)
            % Noisy position fixes of a constant-velocity path
            rs = RandStream('twister', 'Seed', 3);
            dt = 0.224; v = [3; 0; 0.2]; sig = 0.3;
            kf = tcKfInit([5; 10; 3], 0, sig^2*eye(3), 1);
            eRaw = zeros(300, 1); eF = zeros(300, 1);
            for k = 1:300
                t = k*dt; x = [5; 10; 3] + v*t;
                z = x + sig*randn(rs, 3, 1);
                kf = tcKfPredict(kf, t, 0.2);
                kf = tcKfUpdatePos(kf, z, sig^2*eye(3), Inf);
                eRaw(k) = norm(z - x); eF(k) = norm(kf.x(1:3) - x);
            end
            testCase.verifyLessThan(sqrt(mean(eF(50:end).^2)), 0.7*sqrt(mean(eRaw(50:end).^2)));
            testCase.verifyEqual(kf.x(4:6), v, AbsTol = 0.4);
        end
    end

    %% Short mission
    methods (Test, TestTags = {'Slow'})
        function testShortMission(testCase)
            scn = tcScenario('16x4', 'paper', 'footnote2');
            scn.duration = 3;
            traj = tcTrajectory(scn);
            scn.measStd = tcMeasurementStd(scn, 5, 100);
            mis = tcRunMission(scn, traj, 2025);
            testCase.verifyLessThan(mis.summary.acqError, 1.5);
            testCase.verifyLessThan(mis.summary.rmseFilt, 1.0);
            testCase.verifyEqual(mis.summary.rejected, 0);
        end
    end
end
