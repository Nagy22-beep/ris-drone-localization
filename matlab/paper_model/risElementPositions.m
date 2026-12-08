function X = risElementPositions(Naz, Nel, d)
% 3 x (Naz*Nel) element positions on the xz-plane, centred at the RIS centre.
[xg, zg] = meshgrid(((0:Naz-1) - (Naz-1)/2) * d, ((0:Nel-1) - (Nel-1)/2) * d);
X = [xg(:).'; zeros(1, Naz*Nel); zg(:).'];
end
