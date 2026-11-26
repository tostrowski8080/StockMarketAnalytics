import { httpClient } from './httpClient';
import type { AuthRequest, AuthResponse } from '../types';

export const authApi = {
  login: (payload: AuthRequest) =>
    httpClient.post<AuthResponse>('/auth/login', payload).then((r) => r.data),
  register: (payload: AuthRequest) =>
    httpClient.post<AuthResponse>('/auth/register', payload).then((r) => r.data),
};