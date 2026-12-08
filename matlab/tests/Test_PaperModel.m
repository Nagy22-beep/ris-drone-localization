classdef Test_PaperModel < matlab.unittest.TestCase
% TEST_PAPERMODEL  Tests of the paper model.

    properties
        p        % paper parameters
        d0       % true UE-RIS distance [m]
        gridStep % distance grid step of the zero-padded DFT [m]
    end

    properties (TestParameter)
        seed = struct('seed1', 11, 'seed2', 22, 'seed3', 33);
    end

    methods (TestClassSetup)
        function addModelToPath(testCase)
            modelDir = fullfile(fileparts(fileparts(mfilename('fullpath'))), 'paper_model');
            testCase.applyFixture(matlab.unittest.fixtures.PathFixture(modelDir));
        end

        function loadParameters(testCase)
            testCase.p = paperParameters();
            testCase.d0 = norm(testCase.p.xRIS - testCase.p.xUE);
            testCase.gridStep = testCase.p.c / (2 * testCase.p.S * testCase.p.Ts * testCase.p.NDFT);
        end
    end

    %% Mathematical validation
    methods (Test, TestTags = {'Unit'})
        function testChirpSlope(testCase)
            % 3.4345 GHz in 50 us = 68.69 MHz/us, within the AWR6843 limit (100 MHz/us)
            testCase.verifyEqual(testCase.p.S / 1e12, 68.69, AbsTol = 0.01);
        end

        function testSampleRate(testCase)
            testCase.verifyEqual(1 / testCase.p.Ts, 12e6, RelTol = 1e-12);
        end

        function testBeatFrequencyInsideIfBand(testCase)
            fBeat = testCase.p.S * 2 * testCase.d0 / testCase.p.c;
            testCase.verifyLessThan(fBeat, 10e6);   % B_IF = 10 MHz
        end

        function testMaxDistanceMatchesFig5Axis(testCase)
            maxDist = testCase.p.c / (2 * testCase.p.S * testCase.p.Ts);
            testCase.verifyEqual(maxDist, 26.19, AbsTol = 0.01);
        end

        function testMaxVelocity(testCase)
            vMax = testCase.p.lambda / (4 * testCase.p.T);
            testCase.verifyEqual(vMax, 25.0, AbsTol = 0.05);
        end

        function testBeatTonePeakAtTrueDistance(testCase)
            % Eq.(1) single noiseless path, fast-time DFT of Eq.(4): peak at 2*d/c
            n = (0:testCase.p.N-1)';
            tau = 2 * testCase.d0 / testCase.p.c;
            y = exp(-1j*2*pi*testCase.p.S*tau*n*testCase.p.Ts);
            spectrum = abs(ifft(y, testCase.p.NDFT)).^2;
            [~, iPeak] = max(spectrum);
            distPeak = (iPeak - 1) * testCase.gridStep;
            testCase.verifyEqual(distPeak, testCase.d0, AbsTol = testCase.gridStep);
        end

        function testIfft2EqualsEquation4(testCase)
            % Eq.(4) written as DFT matrices vs. the scaled ifft2 used in runTrial
            Y = reshape(1:24, 6, 4) + 1j*reshape(24:-1:1, 6, 4);
            Nd = 9; Kd = 7;
            Fn = exp(1j*2*pi*(0:Nd-1)'*(0:5)/Nd);
            Fk = exp(1j*2*pi*(0:3)'*(0:Kd-1)/Kd);
            zDirect = Fn * Y * Fk;
            zFast = Nd * Kd * ifft2(Y, Nd, Kd);
            testCase.verifyEqual(zFast, zDirect, AbsTol = 1e-10);
        end

        function testBeamGainEqualsNrisWhenAligned(testCase)
            gain = risBeamGain(testCase.p, 0, 0);
            testCase.verifyEqual(abs(gain), testCase.p.Naz * testCase.p.Nel, AbsTol = 1e-9);
        end

        function testBeamGainDropsOffTarget(testCase)
            gain = risBeamGain(testCase.p, 0, 10);
            testCase.verifyLessThan(abs(gain), 0.3 * testCase.p.Naz * testCase.p.Nel);
        end

        function testBeamGainSymmetric(testCase)
            gainPlus  = risBeamGain(testCase.p, 0, 3);
            gainMinus = risBeamGain(testCase.p, 0, -3);
            testCase.verifyEqual(abs(gainPlus), abs(gainMinus), AbsTol = 1e-9);
        end

        function testLocalizationBroadside(testCase)
            xHat = localizeUE(testCase.p, testCase.d0, 0);
            testCase.verifyEqual(xHat, testCase.p.xUE, AbsTol = 1e-12);
        end

        function testLocalizationOffAxis(testCase)
            % 10 m at 30 deg from broadside: [10 sin30, 13.38 - 10 cos30, 0]
            xHat = localizeUE(testCase.p, 10, 30);
            testCase.verifyEqual(xHat, [5; 13.38 - 10*cosd(30); 0], AbsTol = 1e-12);
        end

        function testBeamToBodyGapMatchesFig5(testCase)
            % Analytic gap 11.85 dB; paper Fig. 5 shows about 11 dB
            [pow0, pow1] = pathPowers(testCase.p);
            gapdB = 10*log10(pow0 * (testCase.p.Naz * testCase.p.Nel)^2 / pow1);
            testCase.verifyEqual(gapdB, 11.85, AbsTol = 0.01);
        end

        function testPaperPresetHasNoImpairments(testCase)
            % Default parameters = paper model only
            settings = {testCase.p.risModel, testCase.p.elemPhaseErrDeg, testCase.p.pointingErrDeg};
            testCase.verifyEqual(settings, {'eq1', 0, 0});
        end

        function testCalibratedPresetSettings(testCase)
            % Calibrated preset = assumed hardware impairments (not in the paper)
            pCal = calibratedParameters(testCase.p);
            settings = {pCal.risModel, pCal.elemPhaseErrDeg, pCal.pointingErrDeg};
            testCase.verifyEqual(settings, {'footnote2', 60, 2.5});
        end

        function testCalibratedPresetKeepsTableI(testCase)
            % Calibration must not change any Table I value
            pCal = calibratedParameters(testCase.p);
            tableI = {pCal.fc, pCal.B, pCal.T, pCal.N, pCal.K, pCal.PtdBm, pCal.zetadB, pCal.noisedBm, pCal.tauRB};
            expected = {testCase.p.fc, testCase.p.B, testCase.p.T, testCase.p.N, testCase.p.K, ...
                testCase.p.PtdBm, testCase.p.zetadB, testCase.p.noisedBm, testCase.p.tauRB};
            testCase.verifyEqual(tableI, expected);
        end
    end

    %% Algorithm and numerical validation
    methods (Test, TestTags = {'Unit'})
        function testNoiselessAodIsExact(testCase)
            pTest = testCase.p;
            pTest.noiseOn = false;
            pTest.KDFTrun = pTest.K;
            out = runTrial(pTest, -45:1.5:45, 1, false);
            testCase.verifyEqual(out.psiHat, 0, AbsTol = 1e-12);
        end

        function testNoiselessDistanceRemovesLoopbackDelay(testCase)
            % Without the tau_RB correction the error would be 0.267 m
            pTest = testCase.p;
            pTest.noiseOn = false;
            pTest.KDFTrun = pTest.K;
            out = runTrial(pTest, -45:1.5:45, 1, false);
            testCase.verifyEqual(out.dHat, testCase.d0, AbsTol = testCase.gridStep);
        end

        function testNoiselessVelocityIsZero(testCase)
            pTest = testCase.p;
            pTest.noiseOn = false;
            pTest.KDFTrun = pTest.K;
            out = runTrial(pTest, -45:1.5:45, 1, false);
            testCase.verifyEqual(out.vHat, 0, AbsTol = 1e-12);
        end

        function testSameSeedSameResult(testCase)
            pTest = testCase.p;
            pTest.KDFTrun = pTest.K;
            outA = runTrial(pTest, -45:1.5:45, 7, false);
            outB = runTrial(pTest, -45:1.5:45, 7, false);
            testCase.verifyEqual(outB, outA);
        end
    end

    methods (Test, TestTags = {'Numerical', 'Slow'})
        function testReducedDopplerDftGivesSameEstimates(testCase, seed)
            % Justifies kdftMC = K in the Monte Carlo loops (static scene)
            pFull = testCase.p;
            pFast = testCase.p;
            pFast.KDFTrun = pFast.K;
            outFull = runTrial(pFull, -45:1.5:45, seed, false);
            outFast = runTrial(pFast, -45:1.5:45, seed, false);
            testCase.verifyEqual([outFast.psiHat, outFast.dHat], ...
                [outFull.psiHat, outFull.dHat], AbsTol = 1e-12);
        end
    end

    %% Sensitivity validation (behaviour predicted by theory)
    methods (Test, TestTags = {'Sensitivity', 'Slow'})
        function testVeryLowSnrBreaksEstimation(testCase)
            % +40 dB noise: the signal falls below the noise peaks
            pTest = testCase.p;
            pTest.KDFTrun = pTest.K;
            pTest.noisedBm = pTest.noisedBm + 40;
            mae = monteCarloPoint(pTest, -45:1.5:45, 20, 100);
            testCase.verifyGreaterThan(mae(2), 5);
        end

        function testSmallRisLetsBodyPeakWin(testCase)
            % RIS 4 x 2: body reflection is stronger, so d_hat = d0 - c*tauRB/2
            pTest = testCase.p;
            pTest.KDFTrun = pTest.K;
            pTest.Naz = 2;
            mae = monteCarloPoint(pTest, -45:1.5:45, 20, 100);
            testCase.verifyEqual(mae(1), testCase.p.c * testCase.p.tauRB / 2, ...
                AbsTol = testCase.gridStep);
        end

        function testLargerRisKeepsDistanceAccurate(testCase)
            pTest = testCase.p;
            pTest.KDFTrun = pTest.K;
            pTest.Naz = 64;
            mae = monteCarloPoint(pTest, -45:1.5:45, 20, 100);
            testCase.verifyLessThan(mae(1), testCase.gridStep);
        end
    end
end
