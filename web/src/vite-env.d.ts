/// <reference types="vite/client" />

interface ImportMetaEnv {
  // Base origin of the API server, e.g. https://api.example.com
  readonly VITE_SERVER_URL?: string;
}

interface ImportMeta {
  readonly env: ImportMetaEnv;
}
