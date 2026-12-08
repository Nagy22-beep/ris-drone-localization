function b = tbLinkBudget(p)
% TBLINKBUDGET  Powers, SNRs and grid quantities that follow from p (no simulation).
%   Powers are per ADC sample, as in Table I:
%   ris_dBm   RIS path with the beam aligned (gain N_RIS), Eq. (8)
%   body_dBm  RIS body reflection, radar equation
%   gap_dB    RIS-beam peak minus RIS-body peak
%   snrSample_dB, snrDFT_dB   SNR before and after the 2D DFT,
%             without the window loss
%   phaseLoss_dB  expected loss of the aligned gain from element phase
%             errors, exp(-sigma^2); 0 without errors

[pow0, pow1] = pathPowers(p);
nRIS = p.Naz * p.Nel;
sig = deg2rad(p.elemPhaseErrDeg);

b.ris_dBm       = 10*log10(pow0 * nRIS^2 / 1e-3);
b.body_dBm      = 10*log10(pow1 / 1e-3);
b.noise_dBm     = p.noisedBm;
b.gap_dB        = b.ris_dBm - b.body_dBm;
b.phaseLoss_dB  = 10*log10(exp(-sig^2));
b.snrSample_dB  = b.ris_dBm - b.noise_dBm;
b.snrDFT_dB     = b.snrSample_dB + 10*log10(p.N * p.K);

b.fs_MHz        = 1 / p.Ts / 1e6;
b.slope_MHzus   = p.S / 1e12;
b.rangeRes_m    = p.c / (2 * p.B);
b.distGrid_m    = p.c / (2 * p.S * p.Ts * p.NDFT);
b.dmax_m        = p.c / (2 * p.S * p.Ts);
b.vmax_ms       = p.lambda / (4 * p.T);
b.dopplerBin_ms = p.c / (2 * p.fc * p.T * p.KDFTrun);
b.numBeams      = numel(-45:p.sweepStep:45);
b.nRIS          = nRIS;
end
