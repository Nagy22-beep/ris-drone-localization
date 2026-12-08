function R = tcPanelFrame(normal)
% TCPANELFRAME  Rotation from a panel's local frame to the world frame.
%   R = tcPanelFrame(n) for a vertical panel whose broadside (inward normal,
%   horizontal) is n. Local axes as in the paper model: elements on local x
%   (azimuth) and local z (elevation), broadside along local -y. Hence
%   R = [u, -n, e_z] with u = e_z x n, and world = pos + R * local.
%   For n = [0; -1; 0] (the paper's RIS) R is the identity.
n  = normal(:) / norm(normal);
ez = [0; 0; 1];
u  = cross(ez, n);
R  = [u, -n, ez];
end
