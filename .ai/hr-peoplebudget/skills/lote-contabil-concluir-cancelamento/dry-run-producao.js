// Roda o script de cancelamento em DRY-RUN contra o cluster de PRODUCAO, sem gravar nada.
//
// Uso (a partir da raiz do hr-workflow-ai):
//   mongosh --nodb --quiet --file <pasta da skill>/dry-run-producao.js
//   com a variavel SCRIPT_PATH apontando para o script ja preenchido, por exemplo
//   SCRIPT_PATH=data/hr-peoplebudget/out/DRHOPERACAO-947/concluir-cancelamento-lote.js
//
// A conexao sai das variaveis de usuario MONGO_PROD_CONNECTIONSTRING e MONGO_PROD_PWD: a senha
// nao passa pela linha de comando nem aparece na saida. FORCE_DRY_RUN anula o APPLY do script,
// entao este executor nunca grava, mesmo que o script tenha APPLY = true.

var uriBase = process.env.MONGO_PROD_CONNECTIONSTRING;
var password = process.env.MONGO_PROD_PWD;
var scriptPath = process.env.SCRIPT_PATH;

if (!uriBase || !password) {
  print('ABORTADO: defina MONGO_PROD_CONNECTIONSTRING e MONGO_PROD_PWD nas variaveis de usuario.');
} else if (!scriptPath) {
  print('ABORTADO: defina SCRIPT_PATH com o caminho do script preenchido.');
} else {
  var parsed = new URL(uriBase);
  parsed.password = encodeURIComponent(password);
  Array.from(parsed.searchParams.keys())
    .filter(function (key) { return key.indexOf('3t.') === 0; })
    .forEach(function (key) { parsed.searchParams.delete(key); });

  db = connect(parsed.toString());
  FORCE_DRY_RUN = true;
  load(scriptPath);
}
