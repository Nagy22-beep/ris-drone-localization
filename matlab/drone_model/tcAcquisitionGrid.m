function grid = tcAcquisitionGrid(scn)
% TCACQUISITIONGRID  Full two-dimensional sweep for the initial acquisition.
az = (-floor(scn.azLim/scn.azStep):floor(scn.azLim/scn.azStep)) * scn.azStep;
el = (-floor(scn.elLim/scn.elStep):floor(scn.elLim/scn.elStep)) * scn.elStep;
[AZ, EL] = meshgrid(az, el);
grid = [AZ(:), EL(:)];
end
