function root = risBridgeSetup()
% RISBRIDGESETUP  Put the bridge and the model folders on the path.
%   root = risBridgeSetup() returns the matlab folder of the repository.
bridgeDir = fileparts(mfilename('fullpath'));
root = fileparts(bridgeDir);
addpath(fullfile(root, 'paper_model'), fullfile(root, 'drone_model'), bridgeDir);
end
