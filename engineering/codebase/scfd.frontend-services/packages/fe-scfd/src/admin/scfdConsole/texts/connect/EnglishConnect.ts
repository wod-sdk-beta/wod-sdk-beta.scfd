/** Contains the English words of the card a reader signs in or connects on. */
export const EnglishConnect = {
  connecting: 'Connecting to SCFD…',
  tagline: 'Your sources, on schedule',
  signInTitle: 'Sign in to SCFD',
  connectTitle: 'Connect to SCFD',
  description: 'Bring your sources, collections and deliveries into one place.',
  signIn: 'Sign in',
  managed: 'Restore the connection through the embedding application.',
  apiKey: 'API key',
  connect: 'Connect',
  keyKept: 'This local tab reconnects on refresh. Disconnect clears the key.',
  keyInMemory: 'The key stays in memory until you disconnect or leave this page.',
};

/** The shape every language of these texts has. */
export type ConnectTexts = typeof EnglishConnect;
