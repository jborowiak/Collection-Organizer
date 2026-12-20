// Exports the ASP.NET Core development certificate for `ng serve`, so that the app runs at
// https://localhost:7100 with a certificate the browser already trusts (the API uses the same one).
// Runs before `npm start`; does nothing when the files exist. Trust it once with
// `dotnet dev-certs https --trust`.
import { execFileSync } from 'node:child_process';
import { existsSync, mkdirSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const folder = join(dirname(fileURLToPath(import.meta.url)), '..', '.certs');
const certificate = join(folder, 'localhost.pem');
const key = join(folder, 'localhost.key');

if (existsSync(certificate) && existsSync(key)) {
  process.exit(0);
}

mkdirSync(folder, { recursive: true });
execFileSync(
  'dotnet',
  ['dev-certs', 'https', '--export-path', certificate, '--format', 'Pem', '--no-password'],
  { stdio: 'inherit' },
);
