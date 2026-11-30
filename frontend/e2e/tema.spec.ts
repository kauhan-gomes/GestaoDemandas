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

  // Volta para modo claro.
  await page.getByTestId('botao-tema').click();
  await expect(raiz).toHaveAttribute('data-tema', 'claro');
});
