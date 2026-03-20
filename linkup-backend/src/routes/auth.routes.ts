import { Router } from 'express';
import { authController } from '../controllers/auth.controller';
import { authRateLimiter, otpVerifyRateLimiter } from '../middleware/rateLimiter';
import { authenticate } from '../middleware/authenticate';

const router = Router();

// OTP flow (replaces register/login)
router.post('/otp/request', authRateLimiter, authController.requestOtp);
router.post('/otp/verify', authRateLimiter, otpVerifyRateLimiter, authController.verifyOtp);

// Token management
router.post('/refresh', authRateLimiter, authController.refresh);
router.post('/logout', authController.logout);
router.post('/logout-all', authenticate, authController.logoutAll);

export default router;
