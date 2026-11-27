export const CATALOG_BACKGROUNDS = [
  { code: 'frame-wood', name: 'Marco de madera & roble' },
  { code: 'frame-chalkboard', name: 'Marco pizarra & madera rústica' },
  { code: 'frame-gold', name: 'Marco dorado bistro / fine dining' },
  { code: 'frame-vintage', name: 'Marco vintage & filigrana' },
  { code: 'frame-minimalist', name: 'Marco minimalista editorial' },
  { code: 'wood-light', name: 'Madera nórdica' },
  { code: 'wood-dark', name: 'Madera & nogal tostado' },
  { code: 'marble-white', name: 'Mármol Carrara & oro' },
  { code: 'marble-dark', name: 'Mármol negro & esmeralda' },
  { code: 'chalkboard', name: 'Pizarra bistro & tiza' },
  { code: 'kraft', name: 'Papel kraft artesanal' },
  { code: 'parchment', name: 'Crema & destellos dorados' },
  { code: 'linen', name: 'Lino sage & oliva natural' },
  { code: 'concrete', name: 'Concreto & terracota loft' },
  { code: 'tile', name: 'Mosaico azul & limón' },
  { code: 'terrazzo', name: 'Terrazo pop multicolor' },
  { code: 'coffee-beans', name: 'Granos de café & caramelo' },
  { code: 'ground-coffee', name: 'Mocha velvet & canela' },
  { code: 'cocoa', name: 'Choco gourmet & ámbar' },
  { code: 'wheat', name: 'Trigo dorado & atardecer' },
  { code: 'spices', name: 'Especias & azafrán vibrante' },
  { code: 'herbs', name: 'Jardín botánico & menta' },
  { code: 'tomato-basil', name: 'Trattoria tomate & albahaca' },
  { code: 'citrus', name: 'Fiesta cítrica naranja & lima' },
  { code: 'mexican-textile', name: 'Textil sarape mexicano' },
  { code: 'plate-watermark', name: 'Gourmet alta cocina' },
  { code: 'coffee-cup-watermark', name: 'Cafetería & latte art' },
  { code: 'cake-watermark', name: 'Pastelería dulce berry' },
  { code: 'burger-watermark', name: 'Burger house & cheddar' },
  { code: 'tacos-watermark', name: 'Taquería viva & limón' },
  { code: 'hotdog-watermark', name: 'Street food & mostaza' },
  { code: 'pizza-watermark', name: 'Pizzería rústica italiana' },
  { code: 'cupcake-watermark', name: 'Cupcake candy & fresa' },
  { code: 'donut-watermark', name: 'Donas glaseadas & chispas' },
  { code: 'fries-watermark', name: 'Fast food retro & soda' },
  { code: 'nails-art', name: 'Nails & esmaltes blush' },
  { code: 'beauty-cosmetics', name: 'Cosméticos & glamour' },
  { code: 'spa-wellness', name: 'Spa, bienestar & loto' },
  { code: 'salon-hair', name: 'Estilismo & hair salon' },
  { code: 'rose-gold', name: 'Destellos oro rosa' },
] as const;

const validCodes = new Set<string>(CATALOG_BACKGROUNDS.map(background => background.code));

export function catalogBackgroundImage(code: string): string | null {
  return validCodes.has(code) ? `url("/catalog-backgrounds/${code}.svg")` : null;
}

export function catalogBackgroundPreviewImage(code: string): string | null {
  const image = catalogBackgroundImage(code);
  return image ? `linear-gradient(rgba(255,255,255,.35),rgba(255,255,255,.35)),${image}` : null;
}

export function catalogBackgroundThumbnail(code: string): string {
  return validCodes.has(code) ? `/catalog-backgrounds/${code}.svg` : '/catalog-backgrounds/parchment.svg';
}
