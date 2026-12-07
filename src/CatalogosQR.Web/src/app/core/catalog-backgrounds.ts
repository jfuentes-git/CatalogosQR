export type CatalogBackgroundCategory =
  | 'all'
  | 'primavera'
  | 'verano'
  | 'otono'
  | 'invierno'
  | 'marcos'
  | 'texturas'
  | 'gastronomia'
  | 'belleza';

export interface CatalogBackgroundCategoryOption {
  code: CatalogBackgroundCategory;
  label: string;
}

export interface CatalogBackgroundPreset {
  code: string;
  name: string;
  category: Exclude<CatalogBackgroundCategory, 'all'>;
}

export const CATALOG_BACKGROUND_CATEGORIES: readonly CatalogBackgroundCategoryOption[] = [
  { code: 'all', label: 'Todos los fondos' },
  { code: 'primavera', label: '🌸 Primavera' },
  { code: 'verano', label: '☀️ Verano' },
  { code: 'otono', label: '🍂 Otoño' },
  { code: 'invierno', label: '❄️ Invierno' },
  { code: 'marcos', label: '🖼️ Marcos editoriales' },
  { code: 'texturas', label: '🪨 Texturas y materiales' },
  { code: 'gastronomia', label: '🍽️ Gastronomía y cafetería' },
  { code: 'belleza', label: '✨ Belleza y bienestar' },
] as const;

export const CATALOG_BACKGROUNDS: readonly CatalogBackgroundPreset[] = [
  // Primavera (3 nuevos + 2 existentes)
  { code: 'spring-blossom', name: 'Flores de cerezo & pétalos', category: 'primavera' },
  { code: 'spring-meadow', name: 'Pradera floral & margaritas', category: 'primavera' },
  { code: 'spring-pastel', name: 'Brisa primaveral & mariposas', category: 'primavera' },
  { code: 'herbs', name: 'Jardín botánico & menta', category: 'primavera' },
  { code: 'linen', name: 'Lino sage & oliva natural', category: 'primavera' },

  // Verano (3 nuevos + 3 existentes)
  { code: 'summer-tropical', name: 'Palmeras tropicales & brisa', category: 'verano' },
  { code: 'summer-ocean', name: 'Olas de mar & arena dorada', category: 'verano' },
  { code: 'summer-sunset', name: 'Atardecer coral & sol', category: 'verano' },
  { code: 'citrus', name: 'Fiesta cítrica naranja & lima', category: 'verano' },
  { code: 'tile', name: 'Mosaico azul & limón', category: 'verano' },
  { code: 'terrazzo', name: 'Terrazo pop multicolor', category: 'verano' },

  // Otoño (3 nuevos + 4 existentes)
  { code: 'autumn-leaves', name: 'Hojas de arce & ámbar', category: 'otono' },
  { code: 'autumn-harvest', name: 'Cosecha de calabaza & especias', category: 'otono' },
  { code: 'autumn-woodland', name: 'Bosque otoñal & bellotas', category: 'otono' },
  { code: 'wheat', name: 'Trigo dorado & atardecer', category: 'otono' },
  { code: 'spices', name: 'Especias & azafrán vibrante', category: 'otono' },
  { code: 'cocoa', name: 'Choco gourmet & ámbar', category: 'otono' },
  { code: 'kraft', name: 'Papel kraft artesanal', category: 'otono' },

  // Invierno (3 nuevos + 2 existentes)
  { code: 'winter-snowflakes', name: 'Copos de nieve & hielo azul', category: 'invierno' },
  { code: 'winter-pine', name: 'Pinos nevados & noche boreal', category: 'invierno' },
  { code: 'winter-festive', name: 'Invierno festivo & estrellas doradas', category: 'invierno' },
  { code: 'parchment', name: 'Crema & destellos dorados', category: 'invierno' },
  { code: 'marble-dark', name: 'Mármol negro & esmeralda', category: 'invierno' },

  // Marcos editoriales
  { code: 'frame-wood', name: 'Marco de madera & roble', category: 'marcos' },
  { code: 'frame-chalkboard', name: 'Marco pizarra & madera rústica', category: 'marcos' },
  { code: 'frame-gold', name: 'Marco dorado bistro / fine dining', category: 'marcos' },
  { code: 'frame-vintage', name: 'Marco vintage & filigrana', category: 'marcos' },
  { code: 'frame-minimalist', name: 'Marco minimalista editorial', category: 'marcos' },
  { code: 'frame-terracotta', name: 'Terracota cálida & apetito', category: 'marcos' },
  { code: 'frame-trattoria', name: 'Trattoria italiana & olivo', category: 'marcos' },
  { code: 'frame-espresso', name: 'Café & panadería artesanal', category: 'marcos' },
  { code: 'frame-steakhouse', name: 'Brasa & steakhouse', category: 'marcos' },
  { code: 'frame-noir-gold', name: 'Noir & champán (Alta cocina)', category: 'marcos' },
  { code: 'frame-street-pop', name: 'Street food & burger pop', category: 'marcos' },
  { code: 'frame-fresh-botanical', name: 'Fresco, ensaladas & healthy', category: 'marcos' },
  { code: 'frame-sushi-zen', name: 'Fusión asiática & sushi', category: 'marcos' },
  { code: 'frame-patisserie', name: 'Repostería & brunch parisino', category: 'marcos' },
  { code: 'frame-cantina-fest', name: 'Cantina moderna & antojitos', category: 'marcos' },

  // Texturas y materiales
  { code: 'wood-light', name: 'Madera nórdica', category: 'texturas' },
  { code: 'wood-dark', name: 'Madera & nogal tostado', category: 'texturas' },
  { code: 'marble-white', name: 'Mármol Carrara & oro', category: 'texturas' },
  { code: 'chalkboard', name: 'Pizarra bistro & tiza', category: 'texturas' },
  { code: 'concrete', name: 'Concreto & terracota loft', category: 'texturas' },
  { code: 'mexican-textile', name: 'Textil sarape mexicano', category: 'texturas' },

  // Gastronomía y cafetería
  { code: 'coffee-beans', name: 'Granos de café & caramelo', category: 'gastronomia' },
  { code: 'ground-coffee', name: 'Mocha velvet & canela', category: 'gastronomia' },
  { code: 'tomato-basil', name: 'Trattoria tomate & albahaca', category: 'gastronomia' },
  { code: 'plate-watermark', name: 'Gourmet alta cocina', category: 'gastronomia' },
  { code: 'coffee-cup-watermark', name: 'Cafetería & latte art', category: 'gastronomia' },
  { code: 'cake-watermark', name: 'Pastelería dulce berry', category: 'gastronomia' },
  { code: 'burger-watermark', name: 'Burger house & cheddar', category: 'gastronomia' },
  { code: 'tacos-watermark', name: 'Taquería viva & limón', category: 'gastronomia' },
  { code: 'hotdog-watermark', name: 'Street food & mostaza', category: 'gastronomia' },
  { code: 'pizza-watermark', name: 'Pizzería rústica italiana', category: 'gastronomia' },
  { code: 'cupcake-watermark', name: 'Cupcake candy & fresa', category: 'gastronomia' },
  { code: 'donut-watermark', name: 'Donas glaseadas & chispas', category: 'gastronomia' },
  { code: 'fries-watermark', name: 'Fast food retro & soda', category: 'gastronomia' },

  // Belleza y bienestar
  { code: 'nails-art', name: 'Nails & esmaltes blush', category: 'belleza' },
  { code: 'beauty-cosmetics', name: 'Cosméticos & glamour', category: 'belleza' },
  { code: 'spa-wellness', name: 'Spa, bienestar & loto', category: 'belleza' },
  { code: 'salon-hair', name: 'Estilismo & hair salon', category: 'belleza' },
  { code: 'rose-gold', name: 'Destellos oro rosa', category: 'belleza' },
] as const;

const validCodes = new Set<string>(CATALOG_BACKGROUNDS.map(background => background.code));

export function catalogBackgroundCategoryOf(code: string): CatalogBackgroundCategory {
  return CATALOG_BACKGROUNDS.find(b => b.code === code)?.category ?? 'all';
}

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
