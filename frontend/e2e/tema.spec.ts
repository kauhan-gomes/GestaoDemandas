import { expect, test } from '@playwright/test';
import { EMAIL_GESTORA, entrarPelaTela, SENHA_GESTORA_DEFINITIVA } from './apoio';

/** Tema claro/escuro (@kauhan/ui preset Corporate): alternância em 1 clique, tokens e persistência após recarregar. */
test('alterna entre modo claro e escuro na barra superior e mantém a preferência após recarregar', async ({ page }) => {
  await entrarPelaTela(page, EMAIL_GESTORA, SENHA_GESTORA_DEFINITIVA);

  const raiz = page.locator('html');
  await expect(raiz).toHaveAttribute('data-tema', 'claro');
  await expect(raiz).toHaveAttribute('data-kui-preset', 'corporate');
  await expect(raiz).toHaveAttribute('data-kui-theme', 'light');

  await page.getByTestId('botao-tema').click();
  await expect(raiz).toHaveAttribute('data-tema', 'escuro');
  await expect(raiz).toHaveAttribute('data-kui-theme', 'dark');

  const rgbFundo = await page.evaluate(() => {
    const m = getComputedStyle(document.body).backgroundColor.match(/\d+/g)?.map(Number) ?? [255, 255, 255];
    return m;
  });
  expect(rgbFundo[0]).toBeLessThan(35);
  expect(rgbFundo[1]).toBeLessThan(40);
  expect(rgbFundo[2]).toBeLessThan(50);

  // Recarregar mantém o modo escuro salvo.
  await page.reload();
  await expect(raiz).toHaveAttribute('data-tema', 'escuro');
  await expect(raiz).toHaveAttribute('data-kui-theme', 'dark');
  await expect(page.getByTestId('botao-tema')).toHaveAttribute('aria-label', 'Ativar modo claro');

  // Dispara um aviso (KuiToaster) em modo escuro e garante que o texto permanece claro e legível.
  await page.getByRole('link', { name: 'Modelos', exact: true }).click();
  await page.getByTestId('botao-gerar-agora').click();
  const tituloToast = page.locator('.kui-toast__title').first();
  await expect(tituloToast).toBeVisible();
  const rgbTexto = await tituloToast.evaluate((el) => getComputedStyle(el).color.match(/\d+/g)?.map(Number) ?? [0, 0, 0]);
  expect(rgbTexto[0]).toBeGreaterThan(200);

  // Volta para modo claro.
  await page.getByTestId('botao-tema').click();
  await expect(raiz).toHaveAttribute('data-tema', 'claro');
  await expect(raiz).toHaveAttribute('data-kui-theme', 'light');
});
