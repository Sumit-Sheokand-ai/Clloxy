import { Router } from 'express';
import { authenticate } from '../middleware/authenticate';
import { z } from 'zod';
import * as catalogService from '../services/catalog.service';

const router = Router();
router.use(authenticate);

router.get('/my', async (req, res) => {
  try {
    const catalog = await catalogService.getOrCreateCatalog(req.user!.sub);
    res.json(catalog);
  } catch {
    res.status(500).json({ error: 'Internal error' });
  }
});

router.post('/products', async (req, res) => {
  try {
    const schema = z.object({
      name: z.string().min(1).max(200),
      description: z.string().max(1000).optional(),
      price: z.number().positive().optional(),
      currency: z.string().length(3).optional(),
      imageUrl: z.string().url().optional(),
      productCode: z.string().max(100).optional(),
    });
    const parsed = schema.safeParse(req.body);
    if (!parsed.success) {
      res.status(400).json({ error: parsed.error.flatten() });
      return;
    }
    const product = await catalogService.addProduct(req.user!.sub, parsed.data);
    res.status(201).json(product);
  } catch {
    res.status(500).json({ error: 'Internal error' });
  }
});

router.delete('/products/:id', async (req, res) => {
  try {
    await catalogService.deleteProduct(req.user!.sub, req.params.id);
    res.json({ ok: true });
  } catch (err: unknown) {
    const message = err instanceof Error ? err.message : '';
    if (message.includes('Not found')) {
      res.status(404).json({ error: message });
      return;
    }
    res.status(500).json({ error: 'Internal error' });
  }
});

export default router;
