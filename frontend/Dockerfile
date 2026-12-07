# Front React + Vite — imagem do serviço "front" do docker-compose.
# Roda o servidor de desenvolvimento do Vite (npm run dev) escutando em
# 0.0.0.0:5173, que é o mesmo modo usado no Visual Studio/terminal.
# A base da API NÃO é embutida na imagem: o Vite lê VITE_API_BASE_URL do
# ambiente na subida (o compose passa http://localhost:5080 — quem chama é
# o navegador do usuário, fora do Docker, por isso localhost funciona).
FROM node:22-alpine
WORKDIR /app
COPY package.json package-lock.json ./
RUN npm install --no-audit --no-fund
COPY . ./
EXPOSE 5173
CMD ["npm", "run", "dev", "--", "--host", "0.0.0.0", "--port", "5173"]
