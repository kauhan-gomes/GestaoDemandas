import { test } from '@playwright/test';
import { mkdirSync } from 'node:fs';
import { join } from 'node:path';

/**
 * Capturas de tela para documentação. Só roda quando CAPTURAS_DIR está definida
 * (ex.: $env:CAPTURAS_DIR='C:\caminho'; npx playwright test capturas). Usa o mesmo ambiente real do E2E.
 */
const destino = process.env['CAPTURAS_DIR'];

test.skip(!destino, 'Defina CAPTURAS_DIR para gerar as capturas.');

test('capturas das telas de acesso', async ({ page }) => {
  mkdirSync(destino!, { recursive: true });
  await page.setViewportSize({ width: 1280, height: 800 });

  await page.goto('/entrar');
  await page.getByTestId('email').fill('gestora.e2e@teste.local');
  await page.getByTestId('senha').fill('Senha-Errada-123');
  await page.getByTestId('botao-entrar').click();
  await page.getByTestId('erro-login').waitFor();
  await page.screenshot({ path: join(destino!, 'login-erro.png') });

  await page.getByTestId('senha').fill(process.env['E2E_SENHA_GESTORA']!);
  await page.getByTestId('botao-entrar').click();
  await page.waitForURL(/trocar-senha/);
  await page.getByTestId('senha-atual').fill(process.env['E2E_SENHA_GESTORA']!);
  await page.getByTestId('nova-senha').fill('Abcdefg');
  await page.screenshot({ path: join(destino!, 'trocar-senha.png') });

  await page.getByTestId('nova-senha').fill('Nova-Senha-Forte-123');
  await page.getByTestId('confirmacao').fill('Nova-Senha-Forte-123');
  await page.getByTestId('botao-salvar-senha').click();
  await page.getByTestId('saudacao').waitFor();
  await page.screenshot({ path: join(destino!, 'inicio.png') });

  await page.setViewportSize({ width: 390, height: 780 });
  await page.screenshot({ path: join(destino!, 'inicio-celular.png') });
});
