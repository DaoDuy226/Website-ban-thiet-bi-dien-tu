import axios from 'axios'

const TOKEN_KEY = 'mach_access_token'

export const apiClient = axios.create({
  baseURL: import.meta.env?.VITE_API_BASE_URL || 'https://localhost:7140/api',
  headers: {
    'Content-Type': 'application/json',
  },
})

apiClient.interceptors.request.use((config) => {
  const token = getAccessToken()

  if (token && !config.skipAuth) {
    config.headers.Authorization = `Bearer ${token}`
  }

  return config
})

export function getAccessToken() {
  return localStorage.getItem(TOKEN_KEY)
}

export function saveAccessToken(token) {
  localStorage.setItem(TOKEN_KEY, token)
}

export function clearAccessToken() {
  localStorage.removeItem(TOKEN_KEY)
}
