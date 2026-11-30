import { expect, test } from '@playwright/test';
import { EMAIL_GESTORA, entrarPelaTela, SENHA_GESTORA_DEFINITIVA } from './apoio';

/** Tema claro/escuro (Etapa 14): alternância em 1 clique, aplicação de tokens e persistência após recarregar. */
test('alterna entre modo claro e escuro na barra superior e mantém a preferência após recarregar', async ({ page }) => {
  await entrarPelaTela(page, EMAIL_GESTORA, SENHA_GESTORA_DEFINITIVA);

  const raiz = page.locator('html');
  await expect(raiz).toHaveAttribute('data-tema', 'claro');

  await page.getByTestId('botao-tema').click();
  await expect(raiz).toHaveAttribute('data-tema', 'escuro');

  const fundoEscuro = await page.evaluate(() => getComputedStyle(document.body).backgroundColor);
  expect(fundoEscuro).toBe('rgb(13, 14, 17)');

  // Recarregar mantém o modo escuro salvo.
  await page.reload();
  await expect(raiz).toHaveAttribute('data-tema', 'escuro');
  await expect(page.getByTestId('botao-tema')).toHaveAttribute('aria-label', 'Ativar modo claro');

  // Dispara um aviso (snackbar) em modo escuro e garante que o texto permanece claro e legível.
  await page.getByRole('link', { name: 'Modelos', exact: true }).click();
  await page.getByTestId('botao-gerar-agora').click();
  const labelAviso = page.locator('.mdc-snackbar__label').first();
  await expect(labelAviso).toBeVisible();
  const corTextoAviso = await labelAviso.evaluate((el) => getComputedStyle(el).color);
  expect(corTextoAviso).toBe('rgb(245, 245, 247)');

  // Volta para modo claro.
  await page.getByTestId('botao-tema').click();
  await expect(raiz).toHaveAttribute('data-tema', 'claro');
});
