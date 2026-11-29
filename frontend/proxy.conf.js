// Proxy do servidor de desenvolvimento: /api vai para a API ASP.NET Core (mesma origem para o navegador,
// então os cookies SameSite=Strict funcionam). API_URL permite apontar para outra instância (ex.: testes E2E).
module.exports = {
  '/api': {
    target: process.env.API_URL || 'https://localhost:7096',
    secure: false, // certificado de desenvolvimento do .NET (somente local)
    changeOrigin: false,
    logLevel: 'warn',
  },
};
