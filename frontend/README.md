# TripMate AI — Frontend

React 19 + TypeScript (strict) + Vite + Tailwind CSS v4. Feature-based layout under `src/features`.

```bash
npm install
cp .env.example .env     # set VITE_API_BASE_URL
npm run dev              # http://localhost:5173
npm run typecheck && npm run lint && npm test && npm run build
```

Server state lives in TanStack Query; every API call goes through `src/services/apiClient.ts`, which unwraps the
backend's `{ success, data, error }` envelope and normalises errors.
