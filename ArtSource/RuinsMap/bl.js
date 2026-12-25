// Sends a Python file to the running Blender addon socket (127.0.0.1:9876) as execute_code.
// usage: node bl.js script.py [timeoutSec]
const net = require('net');
const fs = require('fs');
const code = fs.readFileSync(process.argv[2], 'utf8').replace(/^\uFEFF/, '');
const timeout = (parseFloat(process.argv[3]) || 120) * 1000;
const sock = net.createConnection({ host: '127.0.0.1', port: 9876 }, () => {
  sock.write(JSON.stringify({ type: 'execute_code', params: { code } }));
});
let buf = '';
const timer = setTimeout(() => { console.error('TIMEOUT'); sock.destroy(); process.exit(2); }, timeout);
sock.on('data', d => {
  buf += d.toString('utf8');
  try {
    const r = JSON.parse(buf);
    clearTimeout(timer);
    if (r.status === 'error') { console.error('ERROR: ' + r.message); process.exitCode = 1; }
    else { const res = r.result; console.log(typeof res === 'object' && res && 'result' in res ? res.result : JSON.stringify(res, null, 1)); }
    sock.end();
  } catch (e) { /* incomplete */ }
});
sock.on('error', e => { console.error('SOCKET: ' + e.message); process.exit(3); });
