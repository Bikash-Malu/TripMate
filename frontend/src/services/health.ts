import { apiClient, unwrap } from './apiClient'

export interface HealthStatus { status: string; utc: string }
export const getHealth = () => unwrap<HealthStatus>(apiClient.get('/health'))
