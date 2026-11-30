# Web Client

React 19 + TypeScript (strict) + Vite single-page application for the Social Development
messaging platform. It talks to the ASP.NET Core API over REST and to the SignalR hub at
`/hubs/chat`. Product overview and backend setup are in the root `README.md`.

## Commands

```bash
npm ci              # install exact lockfile versions
npm run dev         # Vite dev server on http://localhost:5173
npm run lint        # ESLint
npx tsc -b          # type-check (also part of build)
npm run build       # type-check + production build into dist/
npm run preview     # serve dist/ locally
npm run test:e2e    # Playwright; needs the API and infrastructure running
```

Node.js 24 LTS is recommended (Node 20 reached end of life on 2026-04-30).

## Configuration

`VITE_SERVER_URL` (see `.env.example`) is the API origin, inlined at build time. The REST base
(`/api`), the hub (`/hubs/chat`) and media URLs are derived from it. Default:
`http://localhost:5071`.

E2E variables: `E2E_BASE_URL` (browser origin, default `http://localhost:5173`) and
`E2E_API_URL` (used to read OTPs from the Development-only test endpoint).

## Structure

| Path | Responsibility |
| --- | --- |
| `src/main.tsx`, `src/App.tsx` | Bootstrap, error boundary, providers, lazy routes |
| `src/pages/` | Route pages; `ChatPage.tsx` coordinates most chat, group and channel UI |
| `src/contexts/` | `AuthContext` (session restore via refresh cookie), `ChatContext` |
| `src/hooks/` | `useChatActions` (sends, optimistic UI), `useSignalRChatEvents`, `useOfflineSync` |
| `src/services/` | `api.ts` (axios + refresh interceptor), `signalr.ts`, `authToken.ts` (in-memory token), `offlineQueue.ts` + `indexedDB.ts`, `browserNotifications.ts` |
| `src/stores/` | Zustand UI state |
| `src/types/` | Shared TypeScript contracts mirroring API DTOs |
| `public/service-worker.js` | Web Push display and notification click handling |
| `e2e/` | Playwright specs and helpers |

## Known limitations

Tracked in `docs/modernization/AUDIT_FINDINGS.md`: the offline queue only engages when
`navigator.onLine` is false and drops mentions (F-07); SignalR reconnect is a manual 5-second
loop without `withAutomaticReconnect` (F-07); there are no unit/component tests (F-21); and
production code contains many `console.*` calls (F-25).

## Possible lint improvements

The original Vite template suggested type-aware ESLint configs
(`tseslint.configs.recommendedTypeChecked` or `strictTypeChecked`) and React-specific plugins
(`eslint-plugin-react-x`, `eslint-plugin-react-dom`). These are not enabled; evaluate them as a
separate tooling task.
