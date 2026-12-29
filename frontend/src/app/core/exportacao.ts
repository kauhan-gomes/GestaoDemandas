import { buildKuiCsv, downloadKuiCsv, sanitizeKuiCsvCell } from '@kauhan/ui';

/**
 * Delegação DRY para os utilitários oficiais de exportação CSV segura da @kauhan/ui (OWASP + Excel PT-BR).
 */
export const sanitizarCelulaCsv = sanitizeKuiCsvCell;
export const gerarCsv = buildKuiCsv;
export const baixarCsv = downloadKuiCsv;
