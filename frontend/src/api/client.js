import axios from 'axios'
import { useSyncExternalStore } from 'react'

const TOKEN_KEY = 'mach_access_token'
const authEvent = 'mach:auth-changed'
let memoryToken = null
let storageWriteFailed = false

function notifySessionChange() {
  try {
    for (let index = sessionStorage.length - 1; index >= 0; index -= 1) {
      const key = sessionStorage.key(index)
      if (key?.startsWith('mach_vnpay_replay:')) sessionStorage.removeItem(key)
    }
  } catch {
    // Browsers can deny access to session storage.
  }
  window.dispatchEvent(new Event(authEvent))
}

if (typeof window !== 'undefined') {
  window.addEventListener('storage', (event) => {
    if (event.storageArea === localStorage && (event.key === TOKEN_KEY || event.key === null)) {
      storageWriteFailed = false
      notifySessionChange()
    }
  })
}

function subscribe(onChange) {
  window.addEventListener(authEvent, onChange)
  return () => window.removeEventListener(authEvent, onChange)
}

export function useAccessToken() {
  return useSyncExternalStore(subscribe, getAccessToken, () => null)
}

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
}, undefined, { synchronous: true })

export function getAccessToken() {
  if (storageWriteFailed) return memoryToken
  try {
    return localStorage.getItem(TOKEN_KEY)
  } catch {
    return memoryToken
  }
}

export function saveAccessToken(token) {
  const previous = getAccessToken()
  memoryToken = token
  try {
    if (token) localStorage.setItem(TOKEN_KEY, token)
    else localStorage.removeItem(TOKEN_KEY)
    storageWriteFailed = false
  } catch {
    storageWriteFailed = true
  }
  if (getAccessToken() !== previous) notifySessionChange()
}

export function clearAccessToken() {
  saveAccessToken(null)
}
