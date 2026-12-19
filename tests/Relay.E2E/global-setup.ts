import { up } from './lib/stack';

export default async function globalSetup() {
  await up();
}
