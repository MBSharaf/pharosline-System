import fs from 'node:fs';
import http from 'node:http';
import os from 'node:os';
import path from 'node:path';
import { spawn } from 'node:child_process';
import { fileURLToPath } from 'node:url';

const __dirname = path.dirname(fileURLToPath(import.meta.url));
const WEB_DIR = path.resolve(__dirname, '..');
const REPO_ROOT = path.resolve(WEB_DIR, '..', '..');
const DIST_DIR = path.join(WEB_DIR, 'dist');
// E2E_API_DLL: test another build, for example while a running dev server locks the Debug folder
const API_DLL = process.env.E2E_API_DLL || path.join(REPO_ROOT, 'src', 'Pharos.Api', 'bin', 'Debug', 'net11.0', 'Pharos.Api.dll');

const API_PORT = 5099;
const WEB_PORT = 4177;

const MIME = {
  '.html': 'text/html; charset=utf-8',
  '.js': 'application/javascript; charset=utf-8',
  '.css': 'text/css; charset=utf-8',
  '.svg': 'image/svg+xml',
  '.png': 'image/png',
  '.jpg': 'image/jpeg',
  '.jpeg': 'image/jpeg',
  '.webp': 'image/webp',
  '.ico': 'image/x-icon',
  '.json': 'application/json; charset=utf-8',
  '.woff2': 'font/woff2',
};

function startStaticAndProxyServer() {
  return new Promise((resolve) => {
    const server = http.createServer((req, res) => {
      const urlPath = (req.url || '/').split('?')[0];
      if (urlPath.startsWith('/api/') || urlPath.startsWith('/hubs/')) {
        const proxyReq = http.request(
          {
            hostname: '127.0.0.1',
            port: API_PORT,
            path: req.url,
            method: req.method,
            headers: { ...req.headers, host: `127.0.0.1:${API_PORT}` },
          },
          (proxyRes) => {
            res.writeHead(proxyRes.statusCode || 502, proxyRes.headers);
            proxyRes.pipe(res);
          }
        );
        proxyReq.on('error', (err) => {
          // The page closed in the middle of an answer
          if (res.headersSent) return void res.destroy();
          res.writeHead(502, { 'Content-Type': 'text/plain' });
          res.end(`Proxy error: ${err.message}`);
        });
        req.pipe(proxyReq);
        return;
      }

      const rel = urlPath === '/' ? 'index.html' : urlPath.replace(/^\/+/, '');
      let filePath = path.join(DIST_DIR, rel);
      if (!fs.existsSync(filePath) || fs.statSync(filePath).isDirectory()) {
        filePath = path.join(DIST_DIR, 'index.html');
      }
      const ext = path.extname(filePath).toLowerCase();
      res.writeHead(200, { 'Content-Type': MIME[ext] || 'application/octet-stream' });
      fs.createReadStream(filePath).pipe(res);
    });

    server.listen(WEB_PORT, '127.0.0.1', () => resolve(server));
  });
}

async function waitForHealth(timeoutMs = 20000) {
  const start = Date.now();
  while (Date.now() - start < timeoutMs) {
    try {
      const resp = await fetch(`http://127.0.0.1:${API_PORT}/api/health`);
      if (resp.ok) return;
    } catch {
      // retry
    }
    await new Promise((r) => setTimeout(r, 300));
  }
  throw new Error('Isolated E2E API server failed to become healthy within timeout.');
}

async function main() {
  if (!fs.existsSync(API_DLL)) {
    throw new Error(`Compiled API DLL not found at ${API_DLL}. Run dotnet build/test first.`);
  }
  if (!fs.existsSync(path.join(DIST_DIR, 'index.html'))) {
    throw new Error(`Built frontend dist not found at ${DIST_DIR}. Run npm run build first.`);
  }

  const tempRoot = fs.mkdtempSync(path.join(os.tmpdir(), 'pharos-e2e-'));
  const dbPath = path.join(tempRoot, 'e2e.db');
  const keysPath = path.join(tempRoot, 'keys');
  fs.mkdirSync(keysPath, { recursive: true });
  // What the team's sheet looks like to the server before Google is connected
  const person = (code, country) => [code, 'لم تتم المراجعة', country, `Person ${code}`, `Company ${code}`, `${code.toLowerCase()}@client.example`, `عنوان ${code}`, 'نص الرسالة\nسطر تاني', 'نص المتابعة', 'الإدارة العليا', 'مؤكد'];
  fs.writeFileSync(path.join(tempRoot, 'campaign-yallabroker.json'), process.env.E2E_CAMPAIGN_COPY ? fs.readFileSync(process.env.E2E_CAMPAIGN_COPY) : JSON.stringify({
    messages: [['الكود', 'حالة المراجعة', 'الدولة', 'اسم الشخص', 'اسم الشركة', 'البريد', 'عنوان الرسالة', 'نص الرسالة', 'رسالة المتابعة', 'الإدارة', 'حالة البريد'], person('EG-001', 'مصر'), person('EG-002', 'مصر'), person('SA-001', 'السعودية')],
    people: [['الكود', 'المسمى الوظيفي', 'هاتف الشركة', 'LinkedIn', 'الموقع'], ['EG-001', 'CEO', '19000', 'https://www.linkedin.com/in/example', 'https://client.example']],
  }));

  const apiProc = spawn(
    'dotnet',
    [API_DLL, `--urls=http://127.0.0.1:${API_PORT}`],
    {
      cwd: path.join(REPO_ROOT, 'src', 'Pharos.Api'),
      env: {
        ...process.env,
        ASPNETCORE_ENVIRONMENT: 'Development',
        DOTNET_CLI_TELEMETRY_OPTOUT: '1',
        Database__Provider: 'Sqlite',
        ConnectionStrings__Default: `Data Source=${dbPath}`,
        Security__KeyRingPath: keysPath,
        Hangfire__DisableServer: 'true',
        Cors__AllowedOrigins__0: `http://127.0.0.1:${WEB_PORT}`,
      },
      stdio: ['ignore', 'pipe', 'pipe'],
    }
  );

  let apiStderr = '';
  apiProc.stderr.on('data', (chunk) => {
    apiStderr += chunk.toString();
  });

  const webServer = await startStaticAndProxyServer();

  try {
    await waitForHealth();

    // E2E_ONLY=call-e2e.mjs runs one of them
    let exitCode = 0;
    for (const script of process.env.E2E_ONLY ? [process.env.E2E_ONLY] : ['pharos-e2e.mjs', 'native-e2e.mjs', 'call-e2e.mjs']) {
      exitCode ||= await new Promise((resolve) => {
        const runner = spawn(process.execPath, [path.join(__dirname, script)], {
          cwd: WEB_DIR,
          env: { ...process.env, BASE_URL: `http://127.0.0.1:${WEB_PORT}` },
          stdio: 'inherit',
        });
        runner.on('exit', (code) => resolve(code ?? 1));
      });
    }

    if (exitCode !== 0) {
      if (apiStderr) console.error('API STDERR:', apiStderr.slice(-1500));
      process.exitCode = exitCode;
    }
  } finally {
    webServer.close();
    apiProc.kill('SIGTERM');
    await new Promise((r) => setTimeout(r, 400));
    try {
      fs.rmSync(tempRoot, { recursive: true, force: true });
    } catch {
      // ignore locked file cleanup on Windows
    }
  }
}

main().catch((err) => {
  console.error('E2E_HARNESS_FAILED:', err.message);
  process.exit(1);
});
