/**
 * Utilitários puros de exportação CSV (compatível com Excel PT-BR via BOM UTF-8 e separador ';')
 * com proteção contra CSV Formula Injection (OWASP).
 */

const PREFIXOS_FORMULA = new Set(['=', '+', '-', '@', '\t', '\r']);

/** Escapa e sanitiza uma célula CSV contra injeção de fórmulas em planilhas (Excel/LibreOffice). */
export function sanitizarCelulaCsv(valor: string | number | boolean | null | undefined): string {
  if (valor === null || valor === undefined) {
    return '';
  }

  let texto = String(valor);
  if (texto.length === 0) {
    return '';
  }

  // Neutraliza injeção de fórmulas (=, +, -, @, \t, \r), mesmo após espaços iniciais (exceto números negativos puros).
  const semEspacosIniciais = texto.trimStart();
  if (
    semEspacosIniciais.length > 0 &&
    PREFIXOS_FORMULA.has(semEspacosIniciais[0]) &&
    !/^-\d+([.,]\d+)?$/.test(semEspacosIniciais)
  ) {
    texto = `'${texto}`;
  }

  const exigeAspas = /[;"\r\n]/.test(texto);
  const escapado = texto.replace(/"/g, '""');
  return exigeAspas ? `"${escapado}"` : escapado;
}

/** Gera conteúdo CSV completo com BOM UTF-8 (\uFEFF) e quebras CRLF para abertura direta no Excel PT-BR. */
export function gerarCsv(
  cabecalhos: readonly string[],
  linhas: readonly (readonly (string | number | boolean | null | undefined)[])[],
): string {
  const todas = [cabecalhos, ...linhas];
  const corpo = todas.map((linha) => linha.map((c) => sanitizarCelulaCsv(c)).join(';')).join('\r\n');
  return `\uFEFF${corpo}\r\n`;
}

/** Dispara o download de um arquivo CSV no navegador. */
export function baixarCsv(nomeArquivo: string, conteudoCsv: string): void {
  const blob = new Blob([conteudoCsv], { type: 'text/csv;charset=utf-8;' });
  const url = URL.createObjectURL(blob);
  const link = document.createElement('a');
  link.href = url;
  link.download = nomeArquivo;
  link.style.display = 'none';
  document.body.appendChild(link);
  link.click();
  document.body.removeChild(link);
  setTimeout(() => URL.revokeObjectURL(url), 1000);
}
