# Front React — parte da solução única

Este front é um projeto da solução **`../SistemaAnuncios.sln`** (pasta
“01 - Front (React)”). O jeito principal de rodar é por ela: abra a
solução no Visual Studio 2022, escolha o perfil **“Front + Backend
C#”** e aperte F5 — front e API C# sobem juntos. O passo a passo
completo está no **README da raiz** do pacote.

Para rodar só o front no terminal:

```bash
npm install
npm run dev        # http://localhost:5173
npm run build      # conferência de produção (dist/)
npm run typecheck  # tipos do front e do servidor mock
```

- O `.env` desta pasta já aponta para a API C#:
  `VITE_API_BASE_URL=http://localhost:5080`. Para usar o mock
  TypeScript da pasta `server/`, troque para
  `http://localhost:5057` e rode `npm run mock` aqui (ou use o
  perfil “Front + Mock (Bun)” da solução).
- A pasta `server/` é o mock TypeScript (Bun): as mesmas actions da
  API C#, salvando tudo no `data/mock.json` desta pasta. Ele é a
  alternativa de desenvolvimento — o backend de verdade é o
  `../backend/MpIa.Api`.
