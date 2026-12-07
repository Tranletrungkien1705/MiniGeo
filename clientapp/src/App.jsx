import React, { useEffect, useMemo, useState } from 'react'
import { Routes, Route, NavLink, Outlet, useLocation, useNavigate } from 'react-router-dom'
import { api, REGIONS } from './api'
import { BoundaryPreview, CommandPalette, DetailDrawer, EnterpriseBarChart, EnterpriseDonutChart, Icon } from './components/EnterprisePrimitives'

const MODULES = [
  {
    id: 'overview', label: 'Tổng quan', icon: 'dashboard',
    items: [{ to: '/', label: 'Tổng quan Địa giới 2025', tag: 'KPI', icon: 'dashboard', end: true }]
  },
  {
    id: 'catalog', label: 'Cây Hành chính', icon: 'layers',
    items: [
      { to: '/provinces', label: '34 Tỉnh & TP Trung ương', tag: '34 ĐV', icon: 'globe' },
      { to: '/hierarchy', label: 'Phân cấp 2 cấp & Huyện cũ', tag: 'Tree', icon: 'layers' }
    ]
  },
  {
    id: 'lookup', label: 'Tra cứu & Chuyển đổi', icon: 'search',
    items: [
      { to: '/search', label: 'Tìm kiếm & Chuẩn hóa Địa chỉ', tag: 'Lookup', icon: 'search' },
      { to: '/convert', label: 'Chuyển đổi Tỉnh cũ → Mới', tag: '2025', icon: 'switch' }
    ]
  },
  {
    id: 'spatial', label: 'Khoảng cách & Ranh giới', icon: 'compass',
    items: [{ to: '/distance', label: 'Tính khoảng cách & GeoJSON', tag: 'Geo', icon: 'compass' }]
  }
]

function matchItem(it, pathname) {
  return it.end ? pathname === it.to : pathname === it.to || pathname.startsWith(it.to + '/')
}
function Flash({ msg }) { return msg ? <div className={`flash ${msg.ok ? 'ok' : 'err'}`}>{msg.text}</div> : null }

function ShellLayout() {
  const [navFilter, setNavFilter] = useState('')
  const [collapsed, setCollapsed] = useState(false)
  const [cmdOpen, setCmdOpen] = useState(false)
  const loc = useLocation()
  const navigate = useNavigate()

  const flatItems = useMemo(() => MODULES.flatMap(m => m.items.map(it => ({ ...it, group: m.label, path: it.to }))), [])
  const activeMod = useMemo(() => MODULES.find(m => m.items.some(it => matchItem(it, loc.pathname))) || MODULES[0], [loc.pathname])
  const activeItem = useMemo(() => flatItems.find(it => matchItem(it, loc.pathname)) || activeMod.items[0], [flatItems, activeMod, loc.pathname])
  const visibleSubs = useMemo(() => {
    const q = navFilter.trim().toLowerCase()
    return q ? activeMod.items.filter(it => `${it.label} ${it.tag}`.toLowerCase().includes(q)) : activeMod.items
  }, [activeMod, navFilter])

  useEffect(() => {
    const h = (e) => {
      if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === 'k') { e.preventDefault(); setCmdOpen(v => !v) }
      else if (e.key === 'Escape') setCmdOpen(false)
    }
    window.addEventListener('keydown', h)
    return () => window.removeEventListener('keydown', h)
  }, [])

  return (
    <div className="ecore-shell">
      <header className="ecore-topbar">
        <NavLink to="/" className="ecore-brand">
          <div className="ecore-brand-mark">MG</div>
          <div>
            <div className="ecore-brand-name">MiniGeo</div>
            <div className="ecore-brand-sub">Địa giới Hành chính VN 2025</div>
          </div>
        </NavLink>
        <nav className="ecore-top-tabs" aria-label="Phân hệ chính">
          {MODULES.map(m => (
            <button key={m.id} type="button" className={`ecore-top-tab ${m.id === activeMod.id ? 'active' : ''}`}
              onClick={() => { setNavFilter(''); if (!m.items.some(i => matchItem(i, loc.pathname))) navigate(m.items[0].to) }}>
              <Icon name={m.icon} size={15} /><span>{m.label}</span>
            </button>
          ))}
        </nav>
        <div className="ecore-top-right">
          <button type="button" className="ecore-top-btn" onClick={() => setCmdOpen(true)}>
            <Icon name="search" size={14} /><span>Tìm nhanh</span><span className="ecore-kbd">Ctrl+K</span>
          </button>
          <a href="https://minisso.onrender.com/portal" target="_blank" rel="noreferrer" className="ecore-top-btn">
            <span>Portal</span><Icon name="external" size={13} />
          </a>
        </div>
      </header>

      <div className="ecore-body">
        <aside className={`ecore-sidebar ${collapsed ? 'collapsed' : ''}`}>
          <div className="ecore-sidebar-head">
            <span className="ecore-sidebar-title">{activeMod.label}</span>
            <button type="button" className="ecore-collapse-btn" onClick={() => setCollapsed(v => !v)} aria-label="Thu gọn menu">
              <Icon name={collapsed ? 'chevron-right' : 'chevron-left'} size={15} />
            </button>
          </div>
          <div className="ecore-sidebar-search">
            <input value={navFilter} onChange={e => setNavFilter(e.target.value)} placeholder={`Lọc trong ${activeMod.label}…`} />
          </div>
          <nav className="ecore-subnav">
            {visibleSubs.map(it => (
              <NavLink key={it.to} to={it.to} end={it.end} className={({ isActive }) => `ecore-sublink ${isActive ? 'active' : ''}`}>
                <Icon name={it.icon} size={15} /><span>{it.label}</span>
                {it.tag && <span className="ecore-sub-badge">{it.tag}</span>}
              </NavLink>
            ))}
          </nav>
          <div className="ecore-sidebar-foot">
            <span>MiniGeo v2.0</span><span className="mono" style={{ fontSize: 10.5, color: 'var(--brand)' }}>VN 2025</span>
          </div>
        </aside>

        <div className="ecore-main">
          <div className="ecore-subbar">
            <div className="breadcrumb"><span>MiniGeo</span><span>›</span><span>{activeMod.label}</span><span>›</span><strong>{activeItem?.label}</strong></div>
            <div className="subbar-right">
              <div className="topbar-pill"><span className="muted">Chuẩn:</span><b>2 cấp (Tỉnh → Phường/Xã)</b></div>
              <a href={api.exportExcelUrl()} className="btn xs ghost">Xuất Excel (.xlsx)</a>
              <a href={api.exportPdfUrl()} target="_blank" rel="noreferrer" className="btn xs ghost">In / Tải PDF</a>
              <a href="/swagger" target="_blank" rel="noreferrer" className="btn xs ghost">Swagger</a>
            </div>
          </div>
          <main className="content-body"><Outlet /></main>
        </div>
      </div>

      <CommandPalette open={cmdOpen} onClose={() => setCmdOpen(false)} items={flatItems} onNavigate={p => navigate(p)} />
    </div>
  )
}

function ProvinceDrawer({ code, onClose, onJumpDistance }) {
  const [p, setP] = useState(null)
  const [wardFilter, setWardFilter] = useState('')
  const [copied, setCopied] = useState(false)
  useEffect(() => {
    setP(null); setWardFilter(''); setCopied(false)
    if (code) api.province(code).then(r => setP(r.data))
  }, [code])

  const wards = useMemo(() => {
    const list = p?.wards || []
    const q = wardFilter.trim().toLowerCase()
    return q ? list.filter(w => `${w.name} ${w.oldDistrict || ''} ${w.mergedFrom || ''}`.toLowerCase().includes(q)) : list
  }, [p, wardFilter])

  const copyGeo = () => {
    if (p?.boundaryGeoJson && navigator.clipboard) {
      navigator.clipboard.writeText(p.boundaryGeoJson)
      setCopied(true)
      setTimeout(() => setCopied(false), 2000)
    }
  }

  return (
    <DetailDrawer
      open={Boolean(code)}
      onClose={onClose}
      badge={p && <span className="detail-code-pill">MÃ {p.code}</span>}
      title={p ? p.name : 'Đang tải…'}
      subtitle={p ? `${p.kind} · Vùng ${p.region} · Trung tâm HC: ${p.adminCenter || '—'}` : ''}
      footer={p && <>
        <button type="button" className="btn ghost sm" onClick={copyGeo}>{copied ? '✓ Đã sao chép GeoJSON' : 'Sao chép GeoJSON'}</button>
        <div style={{ display: 'flex', gap: 8 }}>
          {onJumpDistance && <button type="button" className="btn sm" onClick={() => onJumpDistance(p.code)}>Tính khoảng cách →</button>}
          <button type="button" className="btn gray sm" onClick={onClose}>Đóng</button>
        </div>
      </>}
    >
      {p && (
        <>
          <div className="detail-section">
            <div className="detail-section-head"><span>Ranh giới & Tọa độ trung tâm</span><span className="mono">{p.latitude?.toFixed(4)}, {p.longitude?.toFixed(4)}</span></div>
            <div style={{ padding: 12 }}>
              <BoundaryPreview geojsonText={p.boundaryGeoJson} lat={p.latitude} lng={p.longitude} label={p.name} />
            </div>
          </div>

          <div className="detail-section">
            <div className="detail-section-head">Chỉ số hành chính</div>
            <div className="detail-kv-grid">
              <div className="detail-kv"><div className="detail-kv-label">Diện tích</div><div className="detail-kv-val tnum">{p.areaKm2 ? p.areaKm2.toLocaleString('vi-VN') + ' km²' : '—'}</div></div>
              <div className="detail-kv"><div className="detail-kv-label">Dân số ước tính</div><div className="detail-kv-val tnum">{p.population ? p.population.toLocaleString('vi-VN') : '—'}</div></div>
              <div className="detail-kv full"><div className="detail-kv-label">Sáp nhập từ đơn vị cũ</div><div className="detail-kv-val">{p.mergedFrom || 'Giữ nguyên địa giới'}</div></div>
            </div>
          </div>

          <div className="detail-section">
            <div className="detail-section-head"><span>Phường / Xã / Đặc khu ({p.wards.length})</span></div>
            <div style={{ padding: '10px 12px', borderBottom: '1px solid #f1f5f9' }}>
              <input placeholder="Lọc theo tên phường/xã hoặc quận/huyện cũ…" value={wardFilter} onChange={e => setWardFilter(e.target.value)} />
            </div>
            <div className="table-wrap" style={{ border: 'none', maxHeight: 280 }}>
              <table><tbody>
                {wards.map(w => (
                  <tr key={w.code}>
                    <td><b>{w.name}</b><div className="muted">{w.oldDistrict ? `Trước: ${w.oldDistrict}` : ''} {w.mergedFrom ? `· (${w.mergedFrom})` : ''}</div></td>
                    <td className="right"><span className="badge info">{w.kind}</span></td>
                  </tr>
                ))}
                {wards.length === 0 && <tr><td colSpan={2} className="muted center" style={{ padding: 16 }}>Chưa có dữ liệu phường/xã chi tiết.</td></tr>}
              </tbody></table>
            </div>
          </div>
        </>
      )}
    </DetailDrawer>
  )
}

function Dashboard() {
  const [d, setD] = useState(null); const [provs, setProvs] = useState([]); const [openCode, setOpenCode] = useState(null)
  const navigate = useNavigate()
  useEffect(() => {
    api.dashboard().then(r => setD(r.data))
    api.provinces().then(r => setProvs(r.data))
  }, [])
  if (!d) return <div className="card"><p className="muted">Đang tải dữ liệu hành chính 2025…</p></div>

  const byRegion = REGIONS.map(reg => ({ label: `Miền ${reg}`, value: provs.filter(p => p.region === reg).length }))
  const kindSlices = [
    { label: 'TP Trung ương', value: d.cities, color: '#0369a1' },
    { label: 'Tỉnh', value: Math.max(0, d.provinces - d.cities), color: '#0ea5e9' }
  ]

  return (
    <>
      <div className="toolbar">
        <div><h1>Tổng quan Địa giới Hành chính VN 2025</h1><div className="muted">Hệ thống danh mục 2 cấp (Quốc gia → Tỉnh/TP → Phường/Xã/Đặc khu) và công cụ chuyển đổi tỉnh cũ.</div></div>
        <div className="sp" />
        <a href={api.exportExcelUrl()} className="btn ghost sm">Xuất Excel (.xlsx)</a>
        <a href={api.exportPdfUrl()} target="_blank" rel="noreferrer" className="btn ghost sm">In / Tải PDF</a>
      </div>
      <div className="kpi-grid">
        <div className="kpi"><div className="kpi-top"><span className="kpi-label">Tổng ĐVHC Cấp tỉnh</span><span className="kpi-icon"><Icon name="globe" /></span></div><div className="kpi-val">{d.provinces}</div><div className="kpi-sub"><span>Sau sáp nhập 2025</span><span className="delta-up">Chuẩn 2025</span></div></div>
        <div className="kpi"><div className="kpi-top"><span className="kpi-label">TP Trực thuộc TW</span><span className="kpi-icon"><Icon name="layers" /></span></div><div className="kpi-val" style={{ color: 'var(--brand)' }}>{d.cities}</div><div className="kpi-sub"><span>Hà Nội, HP, Huế, ĐN, HCM, CT</span></div></div>
        <div className="kpi"><div className="kpi-top"><span className="kpi-label">Phường / Xã / Đặc khu</span><span className="kpi-icon"><Icon name="compass" /></span></div><div className="kpi-val">{d.wards.toLocaleString('vi-VN')}</div><div className="kpi-sub"><span>Đơn vị cơ sở mẫu</span></div></div>
        <div className="kpi"><div className="kpi-top"><span className="kpi-label">Tỉnh cũ đã ánh xạ</span><span className="kpi-icon"><Icon name="switch" /></span></div><div className="kpi-val">{d.oldMapped}</div><div className="kpi-sub"><span>Sẵn sàng chuyển đổi địa chỉ</span></div></div>
      </div>

      <div className="charts-grid">
        <div className="card"><div className="card-header"><h2 className="card-title">Phân bổ Tỉnh/Thành theo 3 Vùng miền</h2><span className="muted">Tổng {provs.length} đơn vị</span></div><EnterpriseBarChart data={byRegion} /></div>
        <div className="card"><div className="card-header"><h2 className="card-title">Cơ cấu Tỉnh & TP Trung ương</h2><span className="muted">Tỷ trọng</span></div><EnterpriseDonutChart slices={kindSlices} centerLabel="Cấp tỉnh" /></div>
      </div>

      <div className="card">
        <div className="card-header"><h2 className="card-title">Danh sách nhanh ĐVHC Cấp tỉnh (Nhấp để xem ranh giới & phường/xã)</h2><NavLink to="/provinces" className="btn xs ghost">Xem tất cả →</NavLink></div>
        <div className="table-wrap">
          <table><thead><tr><th>Mã</th><th>Tỉnh / Thành phố</th><th>Loại</th><th>Vùng</th><th className="right">Diện tích (km²)</th><th>Sáp nhập từ</th></tr></thead>
            <tbody>{provs.slice(0, 10).map(p => (
              <tr key={p.code} className="clickable" onClick={() => setOpenCode(p.code)}>
                <td className="mono"><b>{p.code}</b></td><td><b>{p.name}</b></td>
                <td><span className={`badge ${p.kind.includes('Thành phố') ? 'primary' : 'secondary'}`}>{p.kind}</span></td>
                <td>{p.region}</td><td className="right tnum">{p.areaKm2?.toLocaleString('vi-VN') || '—'}</td>
                <td className="muted">{p.mergedFrom || 'Giữ nguyên'}</td>
              </tr>))}
            </tbody>
          </table>
        </div>
      </div>
      <ProvinceDrawer code={openCode} onClose={() => setOpenCode(null)} onJumpDistance={c => { setOpenCode(null); navigate('/distance?from=' + c) }} />
    </>
  )
}

function Provinces() {
  const [rows, setRows] = useState([]); const [region, setRegion] = useState(''); const [q, setQ] = useState(''); const [openCode, setOpenCode] = useState(null)
  const navigate = useNavigate()
  useEffect(() => { api.provinces(region || null).then(r => setRows(r.data)) }, [region])
  const filtered = useMemo(() => {
    const k = q.trim().toLowerCase()
    return k ? rows.filter(p => `${p.code} ${p.name} ${p.mergedFrom || ''}`.toLowerCase().includes(k)) : rows
  }, [rows, q])

  return (
    <>
      <div className="toolbar">
        <div><h1>34 Tỉnh & Thành phố Trung ương (2025)</h1><div className="muted">Nhấp vào bất kỳ dòng nào để mở ngăn kéo chi tiết, ranh giới GeoJSON và danh sách phường/xã.</div></div>
        <div className="sp" />
        <select style={{ maxWidth: 160 }} value={region} onChange={e => setRegion(e.target.value)}><option value="">— Vùng miền —</option>{REGIONS.map(r => <option key={r} value={r}>Miền {r}</option>)}</select>
        <input style={{ maxWidth: 220 }} placeholder="Lọc tên tỉnh / mã / tỉnh cũ…" value={q} onChange={e => setQ(e.target.value)} />
        <a href={api.exportExcelUrl(region || null)} className="btn ghost sm">Xuất Excel (.xlsx)</a>
        <a href={api.exportPdfUrl(region || null)} target="_blank" rel="noreferrer" className="btn ghost sm">In / Tải PDF</a>
      </div>
      <div className="card" style={{ padding: 0 }}>
        <div className="table-wrap">
          <table><thead><tr><th>Mã</th><th>Tên Tỉnh / TP</th><th>Loại</th><th>Vùng</th><th className="right">Diện tích</th><th className="right">Dân số</th><th className="right">Phường/Xã</th><th>Sáp nhập từ</th></tr></thead>
            <tbody>{filtered.map(p => (
              <tr key={p.code} className="clickable" onClick={() => setOpenCode(p.code)}>
                <td className="mono"><b>{p.code}</b></td><td><b>{p.name}</b></td>
                <td><span className={`badge ${p.kind.includes('Thành phố') ? 'primary' : 'secondary'}`}>{p.kind}</span></td>
                <td>{p.region}</td><td className="right tnum">{p.areaKm2?.toLocaleString('vi-VN') || '—'}</td>
                <td className="right tnum">{p.population ? (p.population / 1e6).toFixed(2) + 'M' : '—'}</td>
                <td className="right tnum">{p.wards}</td><td className="muted">{p.mergedFrom || 'Giữ nguyên'}</td>
              </tr>))}
              {filtered.length === 0 && <tr><td colSpan={8} className="muted center" style={{ padding: 24 }}>Không có tỉnh/thành phù hợp.</td></tr>}
            </tbody>
          </table>
        </div>
      </div>
      <ProvinceDrawer code={openCode} onClose={() => setOpenCode(null)} onJumpDistance={c => { setOpenCode(null); navigate('/distance?from=' + c) }} />
    </>
  )
}

function Hierarchy() {
  const [tree, setTree] = useState(null); const [openCode, setOpenCode] = useState(null)
  const navigate = useNavigate()
  useEffect(() => { api.hierarchy().then(r => setTree(r.data)) }, [])
  if (!tree) return <div className="card"><p className="muted">Đang tải cây hành chính…</p></div>
  return (
    <>
      <div className="toolbar">
        <div><h1>Cây Phân cấp Hành chính ({tree.country})</h1><div className="muted">{tree.model} · Tổng {tree.totalProvinces} tỉnh/TP và {tree.totalWards} phường/xã mẫu.</div></div>
        <div className="sp" />
        <a href={api.exportExcelUrl()} className="btn ghost sm">Xuất Excel (.xlsx)</a>
        <a href={api.exportPdfUrl()} target="_blank" rel="noreferrer" className="btn ghost sm">In / Tải PDF</a>
      </div>
      {tree.regions.map(reg => (
        <div className="card" key={reg.region}>
          <div className="card-header"><h2 className="card-title">Miền {reg.region}</h2><span className="badge primary">{reg.provinceCount} tỉnh/TP · {reg.wardCount} phường/xã</span></div>
          <div className="table-wrap">
            <table><thead><tr><th>Mã</th><th>Tỉnh / Thành phố</th><th>Trung tâm HC</th><th>Đơn vị cũ trước 2025</th><th className="right">Phường/Xã</th></tr></thead>
              <tbody>{reg.provinces.map(p => (
                <tr key={p.code} className="clickable" onClick={() => setOpenCode(p.code)}>
                  <td className="mono"><b>{p.code}</b></td><td><b>{p.name}</b> <span className="muted">({p.kind})</span></td>
                  <td>{p.adminCenter || '—'}</td><td className="muted">{(p.oldUnits || []).join(', ')}</td><td className="right tnum">{p.wardsCount}</td>
                </tr>))}
              </tbody>
            </table>
          </div>
        </div>
      ))}
      <ProvinceDrawer code={openCode} onClose={() => setOpenCode(null)} onJumpDistance={c => { setOpenCode(null); navigate('/distance?from=' + c) }} />
    </>
  )
}

function Search() {
  const [q, setQ] = useState(''); const [hits, setHits] = useState([]); const [auto, setAuto] = useState([])
  const [addr, setAddr] = useState('Phường Sài Gòn, Quận 1, Bình Dương'); const [lookupRes, setLookupRes] = useState(null)
  const [openCode, setOpenCode] = useState(null)

  const onType = async (val) => {
    setQ(val)
    if (val.trim().length >= 1) {
      const r = await api.autocomplete(val.trim(), 8)
      setAuto(r.data || [])
    } else setAuto([])
  }
  const doSearch = async () => { if (q.trim()) { const r = await api.search(q.trim()); setHits(r.data) } }
  const doLookup = async () => { if (addr.trim()) { const r = await api.lookup(addr.trim()); setLookupRes(r.data) } }

  return (
    <>
      <div className="toolbar"><div><h1>Tìm kiếm & Chuẩn hóa Địa chỉ 2025</h1><div className="muted">Gợi ý Autocomplete tức thời và chuẩn hóa chuỗi địa chỉ cũ sang chuẩn 2 cấp mới.</div></div></div>
      <div className="charts-grid">
        <div className="card">
          <div className="card-header"><h2 className="card-title">Tìm kiếm & Autocomplete</h2></div>
          <div style={{ display: 'flex', gap: 8 }}>
            <input value={q} onChange={e => onType(e.target.value)} placeholder="Nhập tên tỉnh, phường/xã, quận cũ…" onKeyDown={e => e.key === 'Enter' && doSearch()} />
            <button type="button" className="btn" onClick={doSearch}>Tìm</button>
          </div>
          {auto.length > 0 && (
            <div style={{ marginTop: 10, border: '1px solid var(--border)', borderRadius: 8, overflow: 'hidden' }}>
              {auto.map((a, i) => (
                <div key={i} className="clickable" style={{ padding: '8px 12px', borderBottom: '1px solid #f1f5f9', display: 'flex', justifyContent: 'space-between', cursor: 'pointer' }}
                  onClick={() => a.code && setOpenCode(a.code)}>
                  <div><b>{a.label}</b><div className="muted">{a.subLabel}</div></div>
                  <span className="badge info">{a.level}</span>
                </div>
              ))}
            </div>
          )}
        </div>

        <div className="card">
          <div className="card-header"><h2 className="card-title">Chuẩn hóa Địa chỉ (Address Lookup)</h2></div>
          <div style={{ display: 'flex', gap: 8 }}>
            <input value={addr} onChange={e => setAddr(e.target.value)} placeholder="VD: Phường Sài Gòn, Quận 1, Bình Dương" onKeyDown={e => e.key === 'Enter' && doLookup()} />
            <button type="button" className="btn" onClick={doLookup}>Chuẩn hóa</button>
          </div>
          {lookupRes && (
            <div style={{ marginTop: 12, padding: 12, borderRadius: 8, background: lookupRes.ok ? 'var(--ok-bg)' : 'var(--err-bg)', border: `1px solid ${lookupRes.ok ? 'var(--ok-border)' : 'var(--err-border)'}` }}>
              {lookupRes.ok ? (
                <>
                  <div className="muted">Địa chỉ chuẩn 2025:</div>
                  <div style={{ fontWeight: 800, fontSize: 15, margin: '4px 0' }}>{lookupRes.canonicalAddress}</div>
                  <div className="muted">{lookupRes.note} · Tọa độ: {lookupRes.latitude?.toFixed(4)}, {lookupRes.longitude?.toFixed(4)}</div>
                </>
              ) : <div>{lookupRes.note}</div>}
            </div>
          )}
        </div>
      </div>

      <div className="card" style={{ padding: 0 }}>
        <div className="table-wrap">
          <table><thead><tr><th>Loại</th><th>Tên đơn vị</th><th>Chi tiết</th><th>Mã tỉnh</th></tr></thead>
            <tbody>{hits.map((h, i) => (
              <tr key={i} className="clickable" onClick={() => h.code && setOpenCode(h.code)}>
                <td><span className="badge primary">{h.type}</span></td><td><b>{h.name}</b></td><td className="muted">{h.detail}</td><td className="mono">{h.code || '—'}</td>
              </tr>))}
              {hits.length === 0 && <tr><td colSpan={4} className="muted center" style={{ padding: 20 }}>Nhập từ khóa và nhấn Tìm để liệt kê kết quả.</td></tr>}
            </tbody>
          </table>
        </div>
      </div>
      <ProvinceDrawer code={openCode} onClose={() => setOpenCode(null)} />
    </>
  )
}

function Convert() {
  const [old, setOld] = useState('Vĩnh Phúc'); const [res, setRes] = useState(null); const [err, setErr] = useState(null)
  const doConvert = async (val) => {
    const q = (val ?? old).trim()
    if (!q) return
    try { const r = await api.convert(q); setRes(r.data); setErr(null) } catch (e) { setErr(e.message); setRes(null) }
  }
  useEffect(() => { doConvert('Vĩnh Phúc') }, [])
  return (
    <>
      <div className="toolbar"><div><h1>Chuyển đổi Tỉnh cũ → Tỉnh mới (2025)</h1><div className="muted">Tra cứu nhanh tên tỉnh trước sáp nhập 2025 thuộc về Tỉnh/TP nào hiện nay.</div></div></div>
      <div className="card">
        <div style={{ display: 'flex', gap: 10, flexWrap: 'wrap', alignItems: 'flex-end' }}>
          <div style={{ flex: 1, minWidth: 240 }}><label>Tên tỉnh/thành cũ</label><input value={old} onChange={e => setOld(e.target.value)} placeholder="VD: Vĩnh Phúc, Hải Dương, Bình Dương, Quảng Nam…" onKeyDown={e => e.key === 'Enter' && doConvert()} /></div>
          <button type="button" className="btn" onClick={() => doConvert()}>Chuyển đổi ngay</button>
        </div>
        <div style={{ display: 'flex', gap: 6, flexWrap: 'wrap', marginTop: 12 }}>
          {['Vĩnh Phúc', 'Hải Dương', 'Quảng Nam', 'Bình Dương', 'Bình Định', 'Kiên Giang'].map(ex => (
            <button key={ex} type="button" className="btn xs ghost" onClick={() => { setOld(ex); doConvert(ex) }}>{ex}</button>
          ))}
        </div>
      </div>
      {err && <Flash msg={{ ok: false, text: err }} />}
      {res && (
        <div className="card" style={{ borderLeft: '5px solid var(--ok)' }}>
          <div className="muted">Kết quả ánh xạ hành chính 2025</div>
          <h2 style={{ fontSize: 20, margin: '6px 0 12px' }}>{res.oldName} → <span style={{ color: 'var(--brand)' }}>{res.newProvince}</span></h2>
          <div style={{ display: 'flex', gap: 10 }}>
            <span className="badge primary">{res.kind}</span><span className="badge info">Vùng {res.region}</span>
          </div>
        </div>
      )}
    </>
  )
}

function Distance() {
  const [provs, setProvs] = useState([]); const [from, setFrom] = useState('01'); const [to, setTo] = useState('79'); const [res, setRes] = useState(null)
  const loc = useLocation()
  useEffect(() => {
    const p = new URLSearchParams(loc.search).get('from')
    if (p) setFrom(p)
    api.provinces().then(r => setProvs(r.data))
  }, [])
  const calc = () => { if (from && to) api.distance(from, to).then(r => setRes(r.data)).catch(() => {}) }
  useEffect(() => { calc() }, [from, to])

  return (
    <>
      <div className="toolbar"><div><h1>Tính Khoảng cách & Phương vị (Haversine)</h1><div className="muted">Tính khoảng cách đường chim bay, hướng di chuyển và thời gian ước tính giữa các ĐVHC cấp tỉnh.</div></div></div>
      <div className="card">
        <div className="form-grid" style={{ alignItems: 'end' }}>
          <div><label>Từ Tỉnh / Thành phố</label><select value={from} onChange={e => setFrom(e.target.value)}>{provs.map(p => <option key={p.code} value={p.code}>{p.code} — {p.name}</option>)}</select></div>
          <div><label>Đến Tỉnh / Thành phố</label><select value={to} onChange={e => setTo(e.target.value)}>{provs.map(p => <option key={p.code} value={p.code}>{p.code} — {p.name}</option>)}</select></div>
          <div><button type="button" className="btn" style={{ width: '100%' }} onClick={calc}>Tính khoảng cách</button></div>
        </div>
      </div>
      {res && (
        <div className="kpi-grid">
          <div className="kpi"><div className="kpi-label">Khoảng cách chim bay</div><div className="kpi-val" style={{ color: 'var(--brand)' }}>{res.distanceKm.toLocaleString('vi-VN')} km</div><div className="kpi-sub"><span>{res.fromName} → {res.toName}</span></div></div>
          <div className="kpi"><div className="kpi-label">Phương vị (Bearing)</div><div className="kpi-val">{res.bearing}</div><div className="kpi-sub"><span>Hướng di chuyển chính</span></div></div>
          <div className="kpi"><div className="kpi-label">Ước tính đường bộ</div><div className="kpi-val">{res.estimatedHours} giờ</div><div className="kpi-sub"><span>Tốc độ trung bình 62 km/h</span></div></div>
        </div>
      )}
    </>
  )
}

export default function App() {
  return (
    <Routes>
      <Route path="/" element={<ShellLayout />}>
        <Route index element={<Dashboard />} />
        <Route path="provinces" element={<Provinces />} />
        <Route path="hierarchy" element={<Hierarchy />} />
        <Route path="search" element={<Search />} />
        <Route path="convert" element={<Convert />} />
        <Route path="distance" element={<Distance />} />
      </Route>
    </Routes>
  )
}
