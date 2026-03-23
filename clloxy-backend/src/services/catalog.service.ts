import { query } from '../db/connection';

export async function getOrCreateCatalog(userId: string) {
  const existing = await query<{ id: string; name: string; description: string | null }>(
    'SELECT id, name, description FROM business_catalogs WHERE user_id = $1',
    [userId],
  );
  if (existing.length > 0) {
    const products = await query(
      'SELECT * FROM products WHERE catalog_id = $1 ORDER BY created_at DESC',
      [existing[0].id],
    );
    return { ...existing[0], products };
  }
  const result = await query<{ id: string; name: string; description: string | null }>(
    'INSERT INTO business_catalogs (user_id, name) VALUES ($1, $2) RETURNING id, name, description',
    [userId, 'My Products'],
  );
  return { ...result[0], products: [] };
}

export async function addProduct(
  userId: string,
  data: {
    name: string;
    description?: string;
    price?: number;
    currency?: string;
    imageUrl?: string;
    productCode?: string;
  },
) {
  const catalog = await getOrCreateCatalog(userId);
  const result = await query(
    `INSERT INTO products (catalog_id, name, description, price, currency, image_url, product_code)
     VALUES ($1, $2, $3, $4, $5, $6, $7) RETURNING *`,
    [
      catalog.id,
      data.name,
      data.description ?? null,
      data.price ?? null,
      data.currency ?? 'USD',
      data.imageUrl ?? null,
      data.productCode ?? null,
    ],
  );
  return result[0];
}

export async function deleteProduct(userId: string, productId: string) {
  const check = await query(
    `SELECT p.id FROM products p
     JOIN business_catalogs bc ON p.catalog_id = bc.id
     WHERE p.id = $1 AND bc.user_id = $2`,
    [productId, userId],
  );
  if (check.length === 0) throw new Error('Not found or not owner');
  await query('DELETE FROM products WHERE id = $1', [productId]);
}
