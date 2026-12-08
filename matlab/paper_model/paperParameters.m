function p = paperParameters()
% PAPERPARAMETERS  Table I of Kim et al. (arXiv:2503.21021) plus documented assumptions.

p.c        = 299792458;          % speed of light [m/s]
p.fc       = 60e9;               % carrier frequency [Hz]
p.lambda   = p.c / p.fc;         % wavelength [m] (0.005 m)
p.B        = 3.4345e9;           % sweep bandwidth [Hz]
p.T        = 50e-6;              % chirp duration [s]
p.N        = 600;                % ADC samples per chirp
p.K        = 128;                % chirps per frame
p.Ts       = p.T / p.N;          % sample period [s]
p.S        = p.B / p.T;          % chirp slope [Hz/s]
p.NDFT     = 1199;               % DFT size, fast time
p.KDFT     = 4793;               % DFT size, slow time
p.PtdBm    = 20;                 % transmit power [dBm]
p.GtrxdBi  = 4.7712;             % combined Tx/Rx antenna gain [dBi]
p.RCS      = 19;                 % RCS of the RIS body reflection [m^2]
p.zetadB   = 45.532;             % RIS amplification and loopback loss factor [dB]
p.noisedBm = -63.64;             % noise power per sample [dBm]
p.tauRB    = 1.78e-9;            % RIS loopback delay [s]
p.Delta    = 0.33e-9;            % half-width of the delay window in Eq.(6) [s]
p.Naz      = 16;                 % RIS elements along azimuth (x axis)
p.Nel      = 4;                  % RIS elements along elevation (z axis)
p.dElem    = p.lambda / 2;       % element spacing [m]
p.sweepStep = 1.5;               % RIS sweep step [deg]
p.xUE      = [0; 0; 0];          % true UE position [m]
p.xRIS     = [0; 13.38; 0];      % RIS position [m]
p.psiTrue  = 0;                  % true AoD relative to RIS broadside [deg]
p.vUE      = 0;                  % UE radial velocity [m/s] (static)
p.KDFTrun  = p.KDFT;             % Doppler DFT size actually used in a trial

% Validation switches (defaults = the model of the paper)
p.noiseOn         = true;        % false: noiseless signal (tests only)
p.risModel        = 'eq1';       % 'eq1' (Eq. 1) or 'footnote2' (one-way Tx beam, Rx fixed)
p.elemPhaseErrDeg = 0;           % std of random per-element phase error [deg]
p.pointingErrDeg  = 0;           % std of random RIS pointing error per run [deg]
end
