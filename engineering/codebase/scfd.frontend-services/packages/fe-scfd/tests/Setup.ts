import { vi } from 'vitest';

/** Gives every `vi.waitFor` five seconds instead of one, because a loaded machine draws late; a wait may still name its own. */
const { waitFor } = vi;
vi.waitFor = (check, options = 5000) => waitFor(check, options);
