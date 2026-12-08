function v = tbGet(p, field)
% TBGET  Value of an editable parameter, in the units of p.
switch field
    case 'ueX', v = p.xUE(1);
    case 'ueY', v = p.xUE(2);
    otherwise,  v = p.(field);
end
end
