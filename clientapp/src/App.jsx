import React, { useCallback, useEffect, useMemo, useRef, useState } from 'react'
import { Routes, Route, Outlet, useLocation, useNavigate } from 'react-router-dom'
import { api } from './api'
import { CommandPalette, Icon } from './components/EnterprisePrimitives'
import { Dashboard, Hierarchy, Provinces, WardsDirectory } from './pages/DirectoryPages'
import { Convert, Distance, Search } from './pages/ResolverPages'
import { BorderGatesPage, EstimatorPage, FreightZonesPage, LeadTimesPage } from './pages/LogisticsPages'
import { DealerLocatorPage } from './pages/DealerLocatorPage'
import { Vn34ProvinceStudioPage } from './pages/Vn34ProvinceStudioPage'
import './vinacore-ui/styles/vinacore-responsive.css'
import {
  VinaCopilotDrawer,
  VinaConsentCheckbox,
  VinaI18nProvider,
  VinaLanguageSwitcher,
  VinaNotifBell,
  VinaPageExportProvider,
  VinaRowDetailHost,
  getSsoAuthority,
  setSsoAuthority,
  submitVinaConsent,
  useVinaPageExportContext
} from './vinacore-ui'
import { VinaSkyTopbar } from './vinacore-ui/components/VinaSkyTopbar.jsx'

const MODULES = [
  {
    id: 'overview', label: 'Tổng quan & Báo cáo', icon: 'dashboard',
    items: [
      { to: '/', label: 'Tổng quan & Quy trình 7 bước', tag: 'Chỉ số', icon: 'dashboard', end: true, group: 'Nhóm 4 · Báo cáo thời gian giao hàng' },
      { to: '/lead-times?tab=heatmap', label: 'B7 · Bản đồ nhiệt thời gian giao & Lưu bãi', tag: '34×34', icon: 'truck', group: 'Nhóm 4 · Báo cáo thời gian giao hàng' }
    ]
  },
  {
    id: 'vn34', label: 'Sáp nhập 34 Tỉnh 2025', icon: 'switch',
    items: [
      { to: '/vn34-merger', label: 'Sáp nhập 34 Tỉnh 2025', tag: '34 Tỉnh', icon: 'switch', group: 'Nhóm 1 · Địa giới & Chuẩn hóa địa chỉ' }
    ]
  },
  {
    id: 'catalog', label: 'Địa giới & Chuẩn hóa', icon: 'layers',
    items: [
      { to: '/provinces', label: 'B1 · 34 Tỉnh & TP Trung ương', tag: '34 ĐV', icon: 'globe', group: 'Nhóm 1 · Địa giới & Chuẩn hóa địa chỉ' },
      { to: '/wards', label: 'Phường / Xã / Đặc khu', tag: 'Danh bạ', icon: 'list', group: 'Nhóm 1 · Địa giới & Chuẩn hóa địa chỉ' },
      { to: '/hierarchy', label: 'Phân cấp 2 cấp & Huyện cũ', tag: 'Cây', icon: 'layers', group: 'Nhóm 1 · Địa giới & Chuẩn hóa địa chỉ' },
      { to: '/search', label: 'Tìm kiếm địa chỉ (gợi ý tự động)', tag: 'Tra cứu', icon: 'search', group: 'Nhóm 1 · Địa giới & Chuẩn hóa địa chỉ' },
      { to: '/convert', label: 'B2 · Chuyển đổi 63↔34 & Ngoại lệ', tag: '2025', icon: 'switch', group: 'Nhóm 1 · Địa giới & Chuẩn hóa địa chỉ' }
    ]
  },
  {
    id: 'network', label: 'Cửa khẩu & Đại lý', icon: 'gate',
    items: [
      { to: '/border-gates', label: 'B3 · Cửa khẩu, Cảng ICD & Hub', tag: 'Trực tiếp', icon: 'gate', group: 'Nhóm 2 · Cửa khẩu & Mạng lưới đại lý' },
      { to: '/dealer-locator', label: 'B4 · Bản đồ Định vị 25 Đại lý 3S', tag: 'Leaflet', icon: 'compass', group: 'Nhóm 2 · Cửa khẩu & Mạng lưới đại lý' },
      { to: '/distance', label: 'Đo khoảng cách & Xuất bản đồ', tag: 'Bản đồ', icon: 'compass', group: 'Nhóm 2 · Cửa khẩu & Mạng lưới đại lý' }
    ]
  },
  {
    id: 'control', label: 'Tắc biên & Biểu cước', icon: 'tag',
    items: [
      { to: '/border-gates?tab=reroute', label: 'B5 · Tắc biên & Tự động đổi tuyến', tag: 'Cảnh báo', icon: 'gate', group: 'Nhóm 3 · Điều phối & Bảng giá cước' },
      { to: '/freight-zones', label: 'B6 · Bảng cước vùng xa & vùng khó', tag: '6 vùng', icon: 'tag', group: 'Nhóm 3 · Điều phối & Bảng giá cước' },
      { to: '/estimator', label: 'Báo giá cước & Thời gian giao', tag: 'Báo giá', icon: 'calculator', group: 'Nhóm 3 · Điều phối & Bảng giá cước' }
    ]
  }
]

const SIDEBAR_TIERS = [
  ...MODULES[1].items,
  ...MODULES[2].items,
  ...MODULES[3].items,
  ...MODULES[4].items,
  ...MODULES[0].items
]

// Routes that register useVinaPageExport may render the page-level export bar.
const EXPORT_ROUTES = ['/', '/provinces', '/wards', '/hierarchy', '/search', '/convert', '/distance', '/vn34-merger', '/border-gates', '/freight-zones', '/lead-times', '/estimator', '/dealer-locator']

function readSsoError() {
  try {
    return new URLSearchParams(window.location.search).get('sso_error') || ''
  } catch { return '' }
}

function matchItem(it, pathname, search = '') {
  const [itPath, itQuery] = it.to.split('?')
  if (itQuery) {
    return pathname === itPath && search.includes(itQuery)
  }
  if (itPath === '/border-gates' && search.includes('tab=reroute')) {
    return false
  }
  return it.end ? pathname === itPath : pathname === itPath || pathname.startsWith(itPath + '/')
}

function ShellLayout() {
  const [ssoError, setSsoError] = useState(() => readSsoError())
  const [cmdOpen, setCmdOpen] = useState(false)
  const [seedInfo, setSeedInfo] = useState(null)
  const [geoRole, setGeoRole] = useState('Điều phối Logistics')
  const [consentOpen, setConsentOpen] = useState(false)
  const [consentEmail, setConsentEmail] = useState('dieuphoi@minigeo.vn')
  const [consentName, setConsentName] = useState('Chuyên viên Điều phối')
  const [consentVal, setConsentVal] = useState({ consentProfileAndLogin: false, consentPreferencesAndAiHistory: true })
  const [consentMsg, setConsentMsg] = useState('')
  const [exportBusy, setExportBusy] = useState('')
  const [session, setSession] = useState({
    authenticated: false,
    checked: false,
    name: null,
    email: null,
    tenant: null,
    roles: [],
    ssoLoginUrl: '/api/auth/sso/login',
    ssoAuthority: getSsoAuthority(),
    ssoRegisterUrl: '',
    ssoPortalUrl: ''
  })
  const consentDownOnBackdrop = useRef(false)
  const { exportConfig } = useVinaPageExportContext()
  const loc = useLocation()
  const navigate = useNavigate()

  const fetchSession = useCallback(async () => {
    try {
      const r = await fetch('/api/auth/session', { credentials: 'same-origin' })
      if (r.ok) {
        const data = await r.json()
        if (data?.ssoAuthority) setSsoAuthority(data.ssoAuthority)
        setSession(prev => ({ ...prev, ...data, checked: true }))
        return
      }
    } catch { /* ignore */ }
    setSession(prev => ({ ...prev, checked: true }))
  }, [])

  useEffect(() => { fetchSession() }, [fetchSession])

  const startSsoLogin = useCallback(() => {
    const returnTo = `${window.location.pathname}${window.location.search}${window.location.hash}`
    const base = session?.ssoLoginUrl || '/api/auth/sso/login'
    window.location.assign(`${base}?returnTo=${encodeURIComponent(returnTo)}`)
  }, [session?.ssoLoginUrl])

  useEffect(() => {
    try {
      const url = new URL(window.location.href)
      if (url.searchParams.has('sso_error')) {
        url.searchParams.delete('sso_error')
        window.history.replaceState({}, '', `${url.pathname}${url.search}${url.hash}`)
      }
    } catch { /* ignore */ }
  }, [])

  const ssoRetrying = Boolean(
    ssoError &&
      (() => {
        try {
          return sessionStorage.getItem('vc_sso_retried') !== '1'
        } catch {
          return false
        }
      })()
  )

  useEffect(() => {
    if (session.authenticated) {
      try { sessionStorage.removeItem('vc_sso_retried') } catch (err) { console.warn('[MiniGeo SSO] sessionStorage unavailable:', err) }
      return
    }
    if (!session.checked) return
    if (!ssoError) {
      startSsoLogin()
      return
    }
    try {
      if (sessionStorage.getItem('vc_sso_retried') !== '1') {
        const t = setTimeout(() => {
          try { sessionStorage.setItem('vc_sso_retried', '1') } catch (err) { console.warn('[MiniGeo SSO] sessionStorage set failed:', err) }
          startSsoLogin()
        }, 1200)
        return () => clearTimeout(t)
      }
    } catch (err) { console.warn('[MiniGeo SSO] retry guard skipped:', err) }
  }, [session.checked, session.authenticated, ssoError, startSsoLogin])

  const handleLogout = async () => {
    let ssoLogoutUrl = null
    try {
      const res = await fetch('/api/auth/logout', { method: 'POST', credentials: 'same-origin' })
      const data = await res.json().catch(() => ({}))
      ssoLogoutUrl = data?.ssoLogoutUrl || null
    } catch { /* ignore */ }
    setSession(prev => ({ ...prev, authenticated: false, name: null, email: null, tenant: null, roles: [] }))
    if (ssoLogoutUrl) window.location.assign(ssoLogoutUrl)
  }

  const syncWorkspaceRole = async (nextRole) => {
    setGeoRole(nextRole)
    try {
      const res = await fetch('/api/v1/auth/workspace-session', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        credentials: 'same-origin',
        body: JSON.stringify({ role: nextRole, fullName: consentName, email: consentEmail })
      })
      if (!res.ok) console.warn('[MiniGeo workspace-session] HTTP', res.status)
    } catch (err) {
      console.warn('[MiniGeo workspace-session]', err)
    }
  }

  useEffect(() => { syncWorkspaceRole(geoRole) }, [])

  const flatItems = useMemo(() => SIDEBAR_TIERS.map(it => ({ ...it, path: it.to })), [])
  const activeMod = useMemo(() => MODULES.find(m => m.items.some(it => matchItem(it, loc.pathname, loc.search))) || MODULES[0], [loc.pathname, loc.search])
  const activeItem = useMemo(() => flatItems.find(it => matchItem(it, loc.pathname, loc.search)) || activeMod.items[0], [flatItems, activeMod, loc.pathname, loc.search])

  const skyGroups = useMemo(() => {
    return MODULES.map(m => ({
      id: m.id,
      label: m.label,
      items: m.items.map(it => ({
        id: `${m.id}:${it.to}`,
        label: it.label,
        to: it.to,
        end: it.end,
        badge: it.tag,
        active: matchItem(it, loc.pathname, loc.search)
      }))
    }))
  }, [loc.pathname, loc.search])

  const canExport = EXPORT_ROUTES.includes(loc.pathname) &&
    (typeof exportConfig?.onExportExcel === 'function' || typeof exportConfig?.onExportPdf === 'function')

  useEffect(() => {
    const h = (e) => {
      if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === 'k') { e.preventDefault(); setCmdOpen(v => !v) }
      else if (e.key === 'Escape') setCmdOpen(false)
    }
    window.addEventListener('keydown', h)
    return () => window.removeEventListener('keydown', h)
  }, [])

  useEffect(() => {
    if (!session.authenticated) return
    api.seedStatus()
      .then(r => setSeedInfo(r.data))
      .catch(() => setSeedInfo({ seedState: 'unknown' }))
  }, [session.authenticated])

  const handleExport = async (kind) => {
    if (exportBusy) return
    setExportBusy(kind)
    try {
      const handler = kind === 'xlsx' ? exportConfig?.onExportExcel : exportConfig?.onExportPdf
      if (typeof handler === 'function') {
        await handler()
      }
    } catch (e) {
      alert(e?.message || 'Xuất tệp thất bại.')
    } finally {
      setExportBusy('')
    }
  }

  if (!session.checked || (!session.authenticated && (!ssoError || ssoRetrying))) {
    return (
      <div style={{ minHeight: '100dvh', display: 'grid', placeItems: 'center', background: '#0f172a', color: '#e2e8f0', padding: 24, textAlign: 'center' }}>
        <div>Đang đồng bộ phiên đăng nhập tập trung MiniSSO...</div>
      </div>
    )
  }

  if (!session.authenticated) {
    return (
      <div style={{ minHeight: '100dvh', display: 'grid', placeItems: 'center', background: '#0f172a', padding: 24 }}>
        <div className="card" style={{ maxWidth: 420, width: '100%', textAlign: 'center', margin: 0 }}>
          <h1>MiniGeo</h1>
          <p className="muted">Phiên đăng nhập không hợp lệ hoặc đã hết hạn. Vui lòng đăng nhập lại.</p>
          <div style={{ display: 'grid', gap: 10, marginTop: 14 }}>
            <button type="button" className="btn" onClick={startSsoLogin}>Đăng nhập qua MiniSSO</button>
          </div>
        </div>
      </div>
    )
  }

  return (
    <div className="vsky-shell">
      <VinaRowDetailHost />
      <VinaSkyTopbar
        brandName="MiniGeo"
        brandSub="VN 2025"
        brandMark="MG"
        onBrandClick={() => navigate('/')}
        groups={skyGroups}
        onNavigate={(item) => item?.to && navigate(item.to)}
        showAppSwitcher={true}
        rightSlot={
          <>
            <button type="button" className="vc-tb-btn geo-cmd-btn" onClick={() => setCmdOpen(true)} title="Tìm nhanh (Ctrl+K)">
              <Icon name="search" size={15} /><span className="geo-cmd-label">Tìm nhanh</span><span className="geo-kbd">Ctrl+K</span>
            </button>
            <VinaNotifBell />
            <VinaLanguageSwitcher />
            <span className="geo-top-user" title={`${session.tenant ? `[${session.tenant}] ` : ''}${session.name || session.email || 'Tài khoản'}`}>
              {session.tenant ? `[${session.tenant}] ` : ''}{session.name || session.email || 'Tài khoản'}
            </span>
            <button type="button" className="vc-tb-btn geo-logout-btn" onClick={handleLogout} title="Đăng xuất">
              <Icon name="logout" size={15} /><span className="geo-logout-label">Đăng xuất</span>
            </button>
          </>
        }
      />

      <main className="vsky-main">
        <div className="geo-subbar">
          <div className="breadcrumb"><span>MiniGeo</span><span>›</span><span>{activeMod.label}</span><span>›</span><strong>{activeItem?.label}</strong></div>
          <div className="subbar-right">
            {canExport && typeof exportConfig?.onExportExcel === 'function' && (
              <button type="button" className="btn xs ghost" disabled={!!exportBusy} onClick={() => handleExport('xlsx')} title={`Xuất Excel (.xlsx) · ${exportConfig?.title || activeItem?.label}`}>
                {exportBusy === 'xlsx' ? 'Đang xuất...' : 'Xuất Excel (.xlsx)'}
              </button>
            )}
            {canExport && typeof exportConfig?.onExportPdf === 'function' && (
              <button type="button" className="btn xs ghost" disabled={!!exportBusy} onClick={() => handleExport('pdf')} title={`In / Tải PDF · ${exportConfig?.title || activeItem?.label}`}>
                {exportBusy === 'pdf' ? 'Đang tạo...' : 'In / Tải PDF'}
              </button>
            )}
            <div className="topbar-pill"><span className="muted">Chuẩn:</span><b>2 cấp (Tỉnh → Phường/Xã)</b></div>
            {seedInfo && seedInfo.seedState !== 'ok' && seedInfo.seedState !== 'unknown' && (
              <div className="topbar-pill"><span className="muted">Seed:</span><b>{seedInfo.seedState}</b></div>
            )}
            <select
              aria-label="Vai trò phiên làm việc"
              value={geoRole}
              onChange={e => syncWorkspaceRole(e.target.value)}
              style={{ width: 'auto', padding: '4px 8px', fontSize: 12, fontWeight: 600 }}
            >
              <option value="Điều phối Logistics">Vai trò: Điều phối Logistics</option>
              <option value="CSKH">Vai trò: CSKH</option>
              <option value="Admin">Vai trò: Admin</option>
            </select>
            <button type="button" className="btn xs ghost" onClick={() => { setConsentMsg(''); setConsentOpen(true) }}>NĐ 13/2023</button>
            <a href="/swagger" target="_blank" rel="noreferrer" className="btn xs ghost">Swagger</a>
          </div>
        </div>
        <div className="content-body"><Outlet /></div>
      </main>

      {consentOpen && (
        <div
          className="modal-bg"
          onMouseDown={e => { consentDownOnBackdrop.current = e.target === e.currentTarget }}
          onClick={e => {
            if (consentDownOnBackdrop.current && e.target === e.currentTarget) setConsentOpen(false)
            consentDownOnBackdrop.current = false
          }}
        >
          <div className="modal" role="dialog" aria-modal="true" aria-label="Đồng thuận NĐ 13/2023" onClick={e => e.stopPropagation()}>
            <div className="modal-head">
              <h2>Quản lý Đồng thuận Dữ liệu Cá nhân (NĐ 13/2023)</h2>
              <button type="button" className="btn gray sm" onClick={() => setConsentOpen(false)}>Đóng</button>
            </div>
            <div className="modal-body" style={{ display: 'grid', gap: 12 }}>
              <div className="form-grid">
                <div>
                  <label>Họ tên chuyên viên *</label>
                  <input value={consentName} onChange={e => setConsentName(e.target.value)} required />
                </div>
                <div>
                  <label>Email công việc *</label>
                  <input type="email" value={consentEmail} onChange={e => setConsentEmail(e.target.value)} required />
                </div>
              </div>
              {consentMsg && <div className="flash ok" role="status"><span>{consentMsg}</span></div>}
              <VinaConsentCheckbox
                consentProfileAndLogin={consentVal.consentProfileAndLogin}
                consentPreferencesAndAiHistory={consentVal.consentPreferencesAndAiHistory}
                onChange={setConsentVal}
              />
            </div>
            <div className="modal-foot">
              <button type="button" className="btn gray sm" onClick={() => setConsentOpen(false)}>Đóng</button>
              <button
                type="button"
                className="btn sm"
                disabled={!consentVal.consentProfileAndLogin || !consentEmail.trim() || !consentName.trim()}
                onClick={async () => {
                  try {
                    await submitVinaConsent('', {
                      userId: consentEmail.trim(),
                      email: consentEmail.trim(),
                      fullName: consentName.trim(),
                      role: geoRole,
                      systemCode: 'MiniGeo',
                      consentProfileAndLogin: consentVal.consentProfileAndLogin,
                      consentPreferencesAndAiHistory: consentVal.consentPreferencesAndAiHistory
                    })
                    setConsentMsg('Đã lưu xác nhận đồng thuận NĐ 13/2023.')
                  } catch (ex) {
                    setConsentMsg(ex?.message || 'Lỗi lưu đồng thuận.')
                  }
                }}
              >
                Lưu đồng thuận
              </button>
            </div>
          </div>
        </div>
      )}

      <VinaCopilotDrawer
        key={session?.email || geoRole}
        botName="GeoLocatorCopilot"
        ssoLoginUrl="/api/auth/sso/login"
        roleLabel={(session?.roles && session.roles.length > 0 ? session.roles.join(', ') : geoRole)}
        providerLabel="Gemini 3.5 Flash"
        welcomeMessage="Xin chào! Tôi là GeoLocatorCopilot (Gemini 3.5 Flash AI v1.2.0) — trợ lý Địa giới 34 Tỉnh 2025, Cửa khẩu & Mạng lưới Đại lý 3S của MiniGeo. Hãy hỏi tìm đại lý gần nhất, chuyển đổi 63↔34 tỉnh, kiểm tra vùng phủ cước ODA hoặc tạo phiếu điều phối."
        suggestedPrompts={[
          'Tìm đại lý 3S gần nhất tại Hà Nội',
          'Danh sách đại lý tại TP. Hồ Chí Minh',
          'Kiểm tra vùng phủ dịch vụ và giá cước khu vực TP. Hồ Chí Minh',
          'Tạo phiếu tư vấn đại lý cho anh Minh 0903123456 quan tâm Hyundai Tucson'
        ]}
      />

      <CommandPalette open={cmdOpen} onClose={() => setCmdOpen(false)} items={flatItems} onNavigate={p => navigate(p)} />
    </div>
  )
}

export default function App() {
  return (
    <VinaI18nProvider>
    <VinaPageExportProvider>
      <Routes>
        <Route path="/" element={<ShellLayout />}>
          <Route index element={<Dashboard />} />
          <Route path="provinces" element={<Provinces />} />
          <Route path="wards" element={<WardsDirectory />} />
          <Route path="hierarchy" element={<Hierarchy />} />
          <Route path="search" element={<Search />} />
          <Route path="convert" element={<Convert />} />
          <Route path="vn34-merger" element={<Vn34ProvinceStudioPage />} />
          <Route path="border-gates" element={<BorderGatesPage />} />
          <Route path="freight-zones" element={<FreightZonesPage />} />
          <Route path="lead-times" element={<LeadTimesPage />} />
          <Route path="estimator" element={<EstimatorPage />} />
          <Route path="dealer-locator" element={<DealerLocatorPage />} />
          <Route path="distance" element={<Distance />} />
        </Route>
      </Routes>
    </VinaPageExportProvider>
    </VinaI18nProvider>
  )
}
