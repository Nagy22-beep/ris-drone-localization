function p = calibratedParameters(p)
% CALIBRATEDPARAMETERS  Paper model + hardware impairments (NOT described in the paper).
%   1) footnote-2 beam: only the Tx beam of the RIS is steered (one-way beam),
%      the Rx beam stays on the UE (paper, footnote 2).
%   2) random phase error of each RIS element, std 60 deg, new for each beam
%      (hardware imperfection, phase quantization).
%   3) random pointing error of the RIS beam, std 2.5 deg, new for each run
%      (the measured AoD in Fig. 4 is -3 deg instead of 0 deg).

p.risModel        = 'footnote2';
p.elemPhaseErrDeg = 60;
p.pointingErrDeg  = 2.5;
end
