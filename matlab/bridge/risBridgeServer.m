function risBridgeServer(port, opts)
% RISBRIDGESERVER  MATLAB side of the Unity bridge (schema 2, docs/bridge-protocol.md).
%   risBridgeServer()                      listen on 127.0.0.1:5577 until Ctrl+C
%   risBridgeServer(port, opts)            opts.once = true: return when the client leaves / sends shutdown
%                                          opts.verbose = false: no log lines
if nargin < 1 || isempty(port), port = 5577; end
if nargin < 2, opts = struct(); end
if ~isfield(opts, 'once'), opts.once = false; end
if ~isfield(opts, 'verbose'), opts.verbose = true; end

risBridgeSetup();
server = tcpserver("127.0.0.1", port, "Timeout", 60);
configureTerminator(server, "LF");
cleanup = onCleanup(@() delete(server)); % #ok<NASGU>
say(opts, 'risBridgeServer listening on 127.0.0.1:%d (schema 2, engine tcSweep)', port);

connected = false;
served = 0;
while true
    if ~server.Connected
        if connected
            say(opts, 'client disconnected after %d requests', served);
            connected = false;
            if opts.once, break; end
        end
        pause(0.02);
        continue
    end
    if ~connected
        say(opts, 'client connected: %s:%d', server.ClientAddress, server.ClientPort);
        connected = true;
        served = 0;
    end
    if server.NumBytesAvailable == 0
        pause(0.001);
        continue
    end
    line = readline(server);
    if strlength(line) == 0, continue; end
    [reply, stop, info] = risBridgeHandle(char(line));
    if ~isempty(reply)
        writeline(server, reply);
    end
    if ~isempty(info)
        served = served + 1;
        say(opts, '%s', info);
    end
    if stop
        say(opts, 'shutdown received');
        if opts.once, break; end
    end
end
say(opts, 'risBridgeServer stopped');
end

function say(opts, fmt, varargin)
if opts.verbose
    fprintf(['[%s] ' fmt '\n'], datestr(now, 'HH:MM:SS'), varargin{:}); % #ok<TNOW1,DATST>
end
end
