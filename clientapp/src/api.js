const base = '/api/v1'
async function req(path) {
  const res = await fetch(base + path, { credentials: 'same-origin' })
  const text = await res.text(); const data = text ? JSON.parse(text) : null
  if (!res.ok) throw new Error(data?.error || `Lỗi ${res.status}`)
  return { data, cache: res.headers.get('X-Cache') }
}
export const api = {
  dashboard: () => req('/dashboard'),
  provinces: (region) => req(`/provinces${region ? `?region=${encodeURIComponent(region)}` : ''}`),
  province: (code) => req(`/provinces/${encodeURIComponent(code)}`),
  search: (q) => req(`/search?q=${encodeURIComponent(q)}`),
  convert: (old) => req(`/convert?old=${encodeURIComponent(old)}`)
}
export const REGIONS = ['Bắc', 'Trung', 'Nam']
