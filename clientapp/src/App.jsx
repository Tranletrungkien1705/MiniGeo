import React, { useEffect, useState } from 'react'
import { Routes, Route, NavLink, Outlet } from 'react-router-dom'
import { api, REGIONS } from './api'

function Flash({ msg }) { return msg ? <div className={`flash ${msg.ok ? 'ok' : 'err'}`}>{msg.text}</div> : null }
function Modal({ title, onClose, children }) {
  return (
    <div className="modal-bg" onClick={onClose}>
      <div className="modal" onClick={e => e.stopPropagation()}>
        <div className="row" style={{ marginBottom: 12 }}><h2 style={{ flex: 1, margin: 0 }}>{title}</h2>
          <button className="btn gray sm" style={{ flex: 'none' }} onClick={onClose}>Đóng</button></div>{children}
      </div>
    </div>
  )
}
function Field({ label, children }) { return <div style={{ flex: 1 }}><label>{label}</label>{children}</div> }

function Layout() {
  return (
    <>
      <nav className="nav"><span className="brand">🗺️ MiniGeo</span>
        <NavLink to="/" end>Tổng quan</NavLink><NavLink to="/provinces">Tỉnh/Thành</NavLink>
        <NavLink to="/search">Tìm kiếm</NavLink><NavLink to="/convert">Chuyển đổi địa chỉ cũ</NavLink></nav>
      <div className="wrap"><Outlet /></div>
    </>
  )
}

function Dashboard() {
  const [d, setD] = useState(null); const [cache, setCache] = useState('')
  useEffect(() => { api.dashboard().then(r => { setD(r.data); setCache(r.cache) }) }, [])
  if (!d) return <p className="muted">Đang tải…</p>
  return (
    <>
      <h1>Danh mục hành chính VN 2025 {cache && <span className="pill">cache: {cache}</span>}</h1>
      <p className="muted">Đơn vị hành chính 2 cấp sau sáp nhập 2025 (bỏ cấp huyện): Tỉnh/Thành phố → Phường/Xã/Đặc khu.</p>
      <div className="grid kpis">
        <div className="kpi"><div className="v">{d.provinces}</div><div className="l">Tỉnh</div></div>
        <div className="kpi"><div className="v">{d.cities}</div><div className="l">TP Trung ương</div></div>
        <div className="kpi"><div className="v">{d.wards.toLocaleString('vi-VN')}</div><div className="l">Phường/Xã</div></div>
        <div className="kpi"><div className="v">{d.oldMapped}</div><div className="l">Tỉnh cũ đã ánh xạ</div></div>
      </div>
    </>
  )
}

function Provinces() {
  const [rows, setRows] = useState([]); const [region, setRegion] = useState(''); const [open, setOpen] = useState(null)
  useEffect(() => { api.provinces(region || null).then(r => setRows(r.data)) }, [region])
  return (
    <>
      <div className="toolbar"><h1 style={{ margin: 0, flex: 'none' }}>Tỉnh / Thành phố</h1><div className="sp" />
        <select style={{ maxWidth: 160 }} value={region} onChange={e => setRegion(e.target.value)}><option value="">— Vùng miền —</option>{REGIONS.map(r => <option key={r} value={r}>{r}</option>)}</select></div>
      <div className="card" style={{ padding: 0, overflow: 'auto' }}>
        <table><thead><tr><th>Mã</th><th>Tên</th><th>Loại</th><th>Vùng</th><th className="right">Phường/Xã</th><th>Nhập từ</th></tr></thead>
          <tbody>{rows.map(p => (
            <tr key={p.code} style={{ cursor: 'pointer' }} onClick={() => setOpen(p.code)}>
              <td>{p.code}</td><td><b>{p.name}</b></td><td>{p.kind}</td><td>{p.region}</td><td className="right">{p.wards}</td><td className="muted">{p.mergedFrom || '—'}</td></tr>))}
            {rows.length === 0 && <tr><td colSpan={6} className="muted" style={{ padding: 20 }}>Không có dữ liệu.</td></tr>}</tbody></table>
      </div>
      {open && <ProvinceDetail code={open} onClose={() => setOpen(null)} />}
    </>
  )
}

function ProvinceDetail({ code, onClose }) {
  const [p, setP] = useState(null)
  useEffect(() => { api.province(code).then(r => setP(r.data)) }, [code])
  if (!p) return <Modal title="…" onClose={onClose}><p className="muted">Đang tải…</p></Modal>
  return (
    <Modal title={`${p.name} (${p.code})`} onClose={onClose}>
      <dl className="dl"><dt>Loại</dt><dd>{p.kind}</dd><dt>Vùng</dt><dd>{p.region}</dd>
        {p.mergedFrom && <><dt>Sáp nhập từ</dt><dd>{p.mergedFrom}</dd></>}</dl>
      <div className="section-t">Phường/Xã ({p.wards.length})</div>
      <div style={{ maxHeight: 300, overflow: 'auto' }}>
        <table><tbody>{p.wards.map(w => <tr key={w.code}><td>{w.name}</td><td className="muted">{w.kind}</td><td className="muted" style={{ fontSize: 12 }}>{w.mergedFrom || ''}</td></tr>)}</tbody></table>
      </div>
    </Modal>
  )
}

function Search() {
  const [q, setQ] = useState(''); const [hits, setHits] = useState([])
  const doSearch = async () => { if (q.trim()) { const r = await api.search(q.trim()); setHits(r.data) } }
  return (
    <>
      <h1>Tìm kiếm đơn vị hành chính</h1>
      <div className="card"><div className="row"><Field label="Từ khóa (tên tỉnh/phường/xã)"><input value={q} onChange={e => setQ(e.target.value)} onKeyDown={e => e.key === 'Enter' && doSearch()} /></Field>
        <div style={{ flex: 'none', alignSelf: 'flex-end' }}><button className="btn" onClick={doSearch}>Tìm</button></div></div></div>
      <div className="card" style={{ padding: 0, overflow: 'auto' }}>
        <table><thead><tr><th>Loại</th><th>Tên</th><th>Chi tiết</th></tr></thead>
          <tbody>{hits.map((h, i) => <tr key={i}><td><span className="pill">{h.type}</span></td><td>{h.name}</td><td className="muted">{h.detail}</td></tr>)}
            {hits.length === 0 && <tr><td colSpan={3} className="muted" style={{ padding: 20 }}>Nhập từ khóa để tìm.</td></tr>}</tbody></table>
      </div>
    </>
  )
}

function Convert() {
  const [old, setOld] = useState(''); const [res, setRes] = useState(null); const [err, setErr] = useState(null)
  const doConvert = async () => { try { const r = await api.convert(old.trim()); setRes(r.data); setErr(null) } catch (e) { setErr(e.message); setRes(null) } }
  return (
    <>
      <h1>Chuyển đổi địa chỉ tỉnh cũ → mới (2025)</h1>
      <p className="muted">Nhập tên tỉnh/thành CŨ (trước sáp nhập 2025) để tra tỉnh/thành MỚI tương ứng.</p>
      <div className="card"><div className="row"><Field label="Tỉnh/Thành cũ"><input value={old} onChange={e => setOld(e.target.value)} placeholder="VD: Hà Tây, Vĩnh Phúc…" onKeyDown={e => e.key === 'Enter' && doConvert()} /></Field>
        <div style={{ flex: 'none', alignSelf: 'flex-end' }}><button className="btn" onClick={doConvert}>Chuyển đổi</button></div></div></div>
      {err && <Flash msg={{ ok: false, text: err }} />}
      {res && (
        <div className="card" style={{ borderLeft: '5px solid var(--success)' }}>
          <h2>{res.oldName} → {res.newProvince}</h2>
          <dl className="dl"><dt>Loại</dt><dd>{res.kind}</dd><dt>Vùng</dt><dd>{res.region}</dd></dl>
        </div>
      )}
    </>
  )
}

export default function App() {
  return (
    <Routes>
      <Route path="/" element={<Layout />}>
        <Route index element={<Dashboard />} />
        <Route path="provinces" element={<Provinces />} />
        <Route path="search" element={<Search />} />
        <Route path="convert" element={<Convert />} />
      </Route>
    </Routes>
  )
}
