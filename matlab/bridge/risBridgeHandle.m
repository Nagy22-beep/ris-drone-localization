function [reply, stop, info] = risBridgeHandle(line)
% RISBRIDGEHANDLE  Answer one bridge message (one JSON line).
%   [reply, stop, info] = risBridgeHandle(line)
%   reply  JSON line to send back ('' for none), stop = true after 'shutdown',
%   info   short log text for measure requests ('' otherwise).
stop = false;
info = '';
id = 0;
try
    msg = jsondecode(line);
catch e
    reply = errorReply(0, 'bad_request', ['Invalid JSON: ' e.message]);
    return
end
if isstruct(msg) && isfield(msg, 'id') && isnumeric(msg.id) && isscalar(msg.id)
    id = msg.id;
end
if ~isstruct(msg) || ~isfield(msg, 'type')
    reply = errorReply(id, 'bad_request', 'A message must be an object with a "type".');
    return
end
ver = 1;
if isfield(msg, 'schema_version'), ver = msg.schema_version; end
if ver > 2
    reply = errorReply(id, 'bad_request', sprintf('schema_version %d is newer than supported (2).', ver));
    return
end

switch msg.type
    case 'hello'
        r = envelope('hello_ack', id);
        r.server = 'risBridgeServer (MATLAB)';
        r.server_version = sprintf('2.3 / MATLAB %s', version('-release'));
        r.engines = {'tcSweep'};
        reply = jsonencode(r);
    case 'measure_request'
        try
            tStart = tic;
            [meas, ctx] = risSweepFromRequest(msg);
            r = risResultMessage(msg, meas, ctx, toc(tStart));
            reply = jsonencode(r);
            info = sprintf('window %d: %d beams, panel %d, d = %.3f m, %.2f s', ...
                r.window_k, numel(r.p_ave), ctx.panelId, r.d_hat_m, r.compute_time_s);
        catch e
            reply = errorReply(id, codeOf(e), e.message);
            info = ['error: ' e.message];
        end
    case 'shutdown'
        reply = '';
        stop = true;
    otherwise
        reply = errorReply(id, 'unsupported', sprintf('Message type ''%s'' is not served.', msg.type));
end
end

function r = envelope(type, id)
r = struct('type', type, 'schema_version', 2, 'id', id);
end

function s = errorReply(id, code, text)
r = envelope('error', id);
r.code = code;
r.message = text;
s = jsonencode(r);
end

function code = codeOf(e)
switch e.identifier
    case 'risBridge:badRequest', code = 'bad_request';
    case 'risBridge:unsupported', code = 'unsupported';
    otherwise, code = 'internal';
end
end
