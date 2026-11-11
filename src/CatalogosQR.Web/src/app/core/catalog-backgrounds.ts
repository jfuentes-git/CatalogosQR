export const CATALOG_BACKGROUNDS = [
  { code: 'wood-light', name: 'Madera clara' },
  { code: 'wood-dark', name: 'Madera oscura' },
  { code: 'marble-white', name: 'Mármol claro' },
  { code: 'marble-dark', name: 'Mármol oscuro' },
  { code: 'chalkboard', name: 'Pizarra' },
  { code: 'kraft', name: 'Papel kraft' },
  { code: 'parchment', name: 'Papel crema' },
  { code: 'linen', name: 'Lino' },
  { code: 'concrete', name: 'Cemento' },
  { code: 'tile', name: 'Azulejo' },
  { code: 'terrazzo', name: 'Terrazo' },
  { code: 'coffee-beans', name: 'Granos de café' },
  { code: 'ground-coffee', name: 'Café molido' },
  { code: 'cocoa', name: 'Cacao' },
  { code: 'wheat', name: 'Trigo' },
  { code: 'spices', name: 'Especias' },
  { code: 'herbs', name: 'Hierbas' },
  { code: 'tomato-basil', name: 'Tomate y albahaca' },
  { code: 'citrus', name: 'Cítricos' },
  { code: 'mexican-textile', name: 'Textil mexicano' },
  { code: 'plate-watermark', name: 'Platos' },
  { code: 'coffee-cup-watermark', name: 'Tazas de café' },
  { code: 'cake-watermark', name: 'Pastel' },
  { code: 'burger-watermark', name: 'Hamburguesas' },
  { code: 'tacos-watermark', name: 'Tacos' },
  { code: 'hotdog-watermark', name: 'Hot dogs' },
  { code: 'pizza-watermark', name: 'Pizza' },
  { code: 'cupcake-watermark', name: 'Cupcakes' },
  { code: 'donut-watermark', name: 'Donas' },
  { code: 'fries-watermark', name: 'Papas y bebida' },
] as const;

const validCodes = new Set<string>(CATALOG_BACKGROUNDS.map(background => background.code));

export function catalogBackgroundImage(code: string): string | null {
  return validCodes.has(code) ? `url("/catalog-backgrounds/${code}.svg")` : null;
}

export function catalogBackgroundPreviewImage(code: string): string | null {
  const image = catalogBackgroundImage(code);
  return image ? `linear-gradient(rgba(255,255,255,.5),rgba(255,255,255,.5)),${image}` : null;
}

export function catalogBackgroundThumbnail(code: string): string {
  return validCodes.has(code) ? `/catalog-backgrounds/${code}.svg` : '/catalog-backgrounds/parchment.svg';
}
