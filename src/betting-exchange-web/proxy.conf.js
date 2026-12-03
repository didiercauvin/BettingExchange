// Proxy de développement : /api -> API .NET.
// Sous Aspire, l'URL de l'API est injectée par WithReference(api) ; sinon on retombe sur le port local.
const target =
  process.env['services__api__https__0'] ||
  process.env['services__api__http__0'] ||
  'http://localhost:5031';

module.exports = {
  '/api': {
    target,
    secure: false,
    changeOrigin: true,
  },
};
