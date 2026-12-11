import React, { useEffect, useMemo, useRef, useState } from 'react'

export function Icon({ name, size = 16 }) {
  const props = {
    width: size, height: size, viewBox: '0 0 24 24', fill: 'none',
    stroke: 'currentColor', strokeWidth: 1.9, strokeLinecap: 'round', strokeLinejoin: 'round',
    style: { flexShrink: 0 }
  }
  switch (name) {
    case 'dashboard':  return <svg {...props}><rect x="3" y="3" width="7" height="9" rx="1.5"/><rect x="14" y="3" width="7" height="5" rx="1.5"/><rect x="14" y="12" width="7" height="9" rx="1.5"/><rect x="3" y="16" width="7" height="5" rx="1.5"/></svg>
    case 'globe':      return <svg {...props}><circle cx="12" cy="12" r="10"/><path d="M12 2a14.5 14.5 0 0 0 0 20 14.5 14.5 0 0 0 0-20"/><path d="M2 12h20"/></svg>
    case 'layers':     return <svg {...props}><polygon points="12 2 2 7 12 12 22 7 12 2"/><polyline points="2 17 12 22 22 17"/><polyline points="2 12 12 17 22 12"/></svg>
    case 'search':     return <svg {...props}><circle cx="11" cy="11" r="8"/><path d="m21 21-4.3-4.3"/></svg>
    case 'compass':    return <svg {...props}><circle cx="12" cy="12" r="10"/><polygon points="16.24 7.76 14.12 14.12 7.76 16.24 9.88 9.88 16.24 7.76"/></svg>
    case 'switch':     return <svg {...props}><path d="m16 3 4 4-4 4"/><path d="M20 7H4"/><path d="m8 21-4-4 4-4"/><path d="M4 17h16"/></svg>
    case 'external':   return <svg {...props}><path d="M18 13v6a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V8a2 2 0 0 1 2-2h6"/><polyline points="15 3 21 3 21 9"/><line x1="10" y1="14" x2="21" y2="3"/></svg>
    case 'chevron-left':  return <svg {...props}><polyline points="15 18 9 12 15 6"/></svg>
    case 'chevron-right': return <svg {...props}><polyline points="9 18 15 12 9 6"/></svg>
    case 'chevron-down':  return <svg {...props}><polyline points="6 9 12 15 18 9"/></svg>
    case 'menu':          return <svg {...props}><line x1="4" y1="6" x2="20" y2="6"/><line x1="4" y1="12" x2="20" y2="12"/><line x1="4" y1="18" x2="20" y2="18"/></svg>
    case 'panel-left-close': return <svg {...props}><rect x="3" y="3" width="18" height="18" rx="2"/><path d="M9 3v18"/><path d="m16 15-3-3 3-3"/></svg>
    case 'panel-left-open':  return <svg {...props}><rect x="3" y="3" width="18" height="18" rx="2"/><path d="M9 3v18"/><path d="m14 9 3 3-3 3"/></svg>
    case 'logout':        return <svg {...props}><path d="M9 21H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h4"/><polyline points="16 17 21 12 16 7"/><line x1="21" y1="12" x2="9" y2="12"/></svg>
    case 'x':             return <svg {...props}><line x1="18" y1="6" x2="6" y2="18"/><line x1="6" y1="6" x2="18" y2="18"/></svg>
    case 'truck':      return <svg {...props}><rect x="1" y="3" width="15" height="13" rx="1"/><polygon points="16 8 20 8 23 11 23 16 16 16 16 8"/><circle cx="5.5" cy="18.5" r="2.5"/><circle cx="18.5" cy="18.5" r="2.5"/></svg>
    case 'gate':       return <svg {...props}><path d="M3 21h18"/><path d="M5 21V7l7-4 7 4v14"/><path d="M9 21v-6h6v6"/></svg>
    case 'tag':        return <svg {...props}><path d="M20.59 13.41l-7.17 7.17a2 2 0 0 1-2.83 0L2 12V2h10l8.59 8.59a2 2 0 0 1 0 2.82z"/><line x1="7" y1="7" x2="7.01" y2="7"/></svg>
    case 'calculator': return <svg {...props}><rect x="4" y="2" width="16" height="20" rx="2"/><line x1="8" y1="6" x2="16" y2="6"/><line x1="8" y1="10" x2="8" y2="10.01"/><line x1="12" y1="10" x2="12" y2="10.01"/><line x1="16" y1="10" x2="16" y2="10.01"/><line x1="8" y1="14" x2="8" y2="14.01"/><line x1="12" y1="14" x2="12" y2="14.01"/><line x1="16" y1="14" x2="16" y2="14.01"/><line x1="8" y1="18" x2="12" y2="18"/><line x1="16" y1="18" x2="16" y2="18.01"/></svg>
    case 'list':       return <svg {...props}><line x1="8" y1="6" x2="21" y2="6"/><line x1="8" y1="12" x2="21" y2="12"/><line x1="8" y1="18" x2="21" y2="18"/><line x1="3" y1="6" x2="3.01" y2="6"/><line x1="3" y1="12" x2="3.01" y2="12"/><line x1="3" y1="18" x2="3.01" y2="18"/></svg>
    case 'alert':      return <svg {...props}><path d="M10.29 3.86 1.82 18a2 2 0 0 0 1.71 3h16.94a2 2 0 0 0 1.71-3L13.71 3.86a2 2 0 0 0-3.42 0z"/><line x1="12" y1="9" x2="12" y2="13"/><line x1="12" y1="17" x2="12.01" y2="17"/></svg>
    default:           return <svg {...props}><circle cx="12" cy="12" r="9"/><path d="M12 8v4l2.5 2.5"/></svg>
  }
}

export function Pagination({ page = 1, pageSize = 15, total = 0, onPageChange, onPageSizeChange }) {
  const totalPages = Math.max(1, Math.ceil(total / pageSize))
  const safePage = Math.min(Math.max(1, page), totalPages)
  return (
    <div className="pagination-bar">
      <div className="pagination-info tnum">
        Trang <b>{safePage}</b> / <b>{totalPages}</b> · Tổng <b>{total.toLocaleString('vi-VN')}</b> bản ghi
      </div>
      <div className="pagination-controls">
        {onPageSizeChange && (
          <label className="pagination-size" style={{ marginBottom: 0 }}>
            <span>Hiển thị</span>
            <select value={pageSize} onChange={e => onPageSizeChange(Number(e.target.value))} aria-label="Số dòng mỗi trang">
              <option value={15}>15</option>
              <option value={25}>25</option>
              <option value={50}>50</option>
            </select>
            <span>dòng/trang</span>
          </label>
        )}
        <button type="button" className="btn xs ghost" disabled={safePage <= 1} onClick={() => onPageChange(1)}>« Đầu</button>
        <button type="button" className="btn xs ghost" disabled={safePage <= 1} onClick={() => onPageChange(safePage - 1)}>‹ Trước</button>
        <span className="pill tnum">{safePage} / {totalPages}</span>
        <button type="button" className="btn xs ghost" disabled={safePage >= totalPages} onClick={() => onPageChange(safePage + 1)}>Sau ›</button>
        <button type="button" className="btn xs ghost" disabled={safePage >= totalPages} onClick={() => onPageChange(totalPages)}>Cuối »</button>
      </div>
    </div>
  )
}

export function Modal({ open, title, subtitle, onClose, footer, children }) {
  const downOnBackdrop = useRef(false)
  useEffect(() => {
    if (!open) return
    const h = (e) => { if (e.key === 'Escape') onClose() }
    window.addEventListener('keydown', h)
    return () => window.removeEventListener('keydown', h)
  }, [open, onClose])
  if (!open) return null
  return (
    <div
      className="modal-bg"
      onMouseDown={e => { downOnBackdrop.current = e.target === e.currentTarget }}
      onClick={e => {
        if (downOnBackdrop.current && e.target === e.currentTarget) onClose()
        downOnBackdrop.current = false
      }}
    >
      <div className="modal" role="dialog" aria-modal="true" onClick={e => e.stopPropagation()}>
        <div className="modal-head">
          <div>
            <h2 style={{ margin: 0 }}>{title}</h2>
            {subtitle && <div className="muted">{subtitle}</div>}
          </div>
          <button type="button" className="detail-drawer-close" onClick={onClose} aria-label="Đóng">✕</button>
        </div>
        <div className="modal-body">{children}</div>
        {footer && <div className="modal-foot">{footer}</div>}
      </div>
    </div>
  )
}

export function EnterpriseBarChart({ data = [], height = 210, color = 'var(--brand)' }) {
  const max = Math.max(1, ...data.map(d => Number(d.value) || 0))
  const w = 520, padL = 38, padB = 30, padT = 18, padR = 12
  const chartW = w - padL - padR, chartH = height - padT - padB
  const step = data.length ? chartW / data.length : chartW
  const barW = Math.min(44, step * 0.52)
  return (
    <svg viewBox={`0 0 ${w} ${height}`} style={{ width: '100%', height: 'auto', display: 'block' }}>
      {[0, 0.25, 0.5, 0.75, 1].map((t, i) => {
        const y = padT + chartH * (1 - t)
        return (
          <g key={i}>
            <line x1={padL} y1={y} x2={w - padR} y2={y} stroke="#e2e8f0" strokeDasharray={t === 0 ? undefined : '3 3'} />
            <text x={padL - 6} y={y + 4} textAnchor="end" fontSize="10" fill="#64748b">{Math.round(max * t)}</text>
          </g>
        )
      })}
      {data.map((d, idx) => {
        const val = Number(d.value) || 0
        const h = (val / max) * chartH
        const x = padL + idx * step + (step - barW) / 2
        const y = padT + chartH - h
        return (
          <g key={idx}>
            <title>{`${d.label}: ${val}`}</title>
            <rect x={x} y={y} width={barW} height={Math.max(3, h)} rx="5" fill={d.color || color} opacity="0.92" />
            <text x={x + barW / 2} y={y - 5} textAnchor="middle" fontSize="10.5" fontWeight="700" fill="#334155">{val}</text>
            <text x={x + barW / 2} y={height - 8} textAnchor="middle" fontSize="11" fill="#64748b">{d.label}</text>
          </g>
        )
      })}
    </svg>
  )
}

export function EnterpriseDonutChart({ slices = [], size = 160, centerLabel = 'ĐVHC' }) {
  const sum = slices.reduce((a, b) => a + (Number(b.value) || 0), 0)
  const total = sum || 1
  const r = 56, c = 2 * Math.PI * r
  let offset = 0
  return (
    <div style={{ display: 'flex', alignItems: 'center', gap: 18, flexWrap: 'wrap' }}>
      <svg width={size} height={size} viewBox="0 0 160 160">
        <circle cx="80" cy="80" r={r} fill="none" stroke="#f1f5f9" strokeWidth="19" />
        {slices.map((s, i) => {
          const val = Number(s.value) || 0
          const frac = val / total
          const el = (
            <circle key={i} cx="80" cy="80" r={r} fill="none" stroke={s.color} strokeWidth="19"
              strokeDasharray={`${frac * c} ${c}`} strokeDashoffset={-offset} transform="rotate(-90 80 80)">
              <title>{`${s.label}: ${val}`}</title>
            </circle>
          )
          offset += frac * c
          return el
        })}
        <text x="80" y="76" textAnchor="middle" fontSize="22" fontWeight="800" fill="#0f172a">{sum}</text>
        <text x="80" y="94" textAnchor="middle" fontSize="11" fill="#64748b">{centerLabel}</text>
      </svg>
      <div style={{ display: 'flex', flexDirection: 'column', gap: 7, flex: 1, minWidth: 130 }}>
        {slices.map((s, i) => (
          <div key={i} style={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between', fontSize: 12.5 }}>
            <span style={{ display: 'inline-flex', alignItems: 'center', gap: 7, color: '#334155' }}>
              <span style={{ width: 9, height: 9, borderRadius: 3, background: s.color }} />
              {s.label}
            </span>
            <b className="tnum">{s.value}</b>
          </div>
        ))}
      </div>
    </div>
  )
}

export function BoundaryPreview({ geojsonText, lat, lng, label }) {
  const { coords, parseErr } = useMemo(() => {
    if (!geojsonText) return { coords: [], parseErr: null }
    try {
      const obj = typeof geojsonText === 'string' ? JSON.parse(geojsonText) : geojsonText
      return { coords: obj?.geometry?.coordinates?.[0] || [], parseErr: null }
    } catch (e) {
      return { coords: [], parseErr: e.message }
    }
  }, [geojsonText])

  if (!coords.length) {
    return (
      <div className="muted" style={{ padding: 14, textAlign: 'center' }}>
        {parseErr ? `Không thể dựng ranh giới: ${parseErr}` : `Tọa độ trung tâm: ${lat ?? '—'}, ${lng ?? '—'}`}
      </div>
    )
  }
  const xs = coords.map(p => p[0]), ys = coords.map(p => p[1])
  const minX = Math.min(...xs), maxX = Math.max(...xs), minY = Math.min(...ys), maxY = Math.max(...ys)
  const dx = Math.max(0.01, maxX - minX), dy = Math.max(0.01, maxY - minY)
  const pts = coords.map(([x, y]) => {
    const px = 20 + ((x - minX) / dx) * 200
    const py = 120 - ((y - minY) / dy) * 90
    return `${px.toFixed(1)},${py.toFixed(1)}`
  }).join(' ')
  const cx = lat != null && lng != null ? 20 + ((lng - minX) / dx) * 200 : 120
  const cy = lat != null && lng != null ? 120 - ((lat - minY) / dy) * 90 : 75

  return (
    <svg viewBox="0 0 240 140" style={{ width: '100%', maxHeight: 160, background: '#f0f9ff', borderRadius: 8, display: 'block' }}>
      <polygon points={pts} fill="rgba(3, 105, 161, 0.16)" stroke="#0369a1" strokeWidth="2" strokeLinejoin="round" />
      <circle cx={cx} cy={cy} r="4.5" fill="#0369a1" stroke="#fff" strokeWidth="1.5" />
      <text x={cx} y={cy - 9} textAnchor="middle" fontSize="10" fontWeight="700" fill="#0c4a6e">{label}</text>
    </svg>
  )
}

export function CommandPalette({ open, onClose, items = [], onNavigate }) {
  const [q, setQ] = useState('')
  const downOnBackdrop = useRef(false)
  useEffect(() => { if (!open) setQ('') }, [open])
  const filtered = useMemo(() => {
    const k = q.trim().toLowerCase()
    if (!k) return items.slice(0, 14)
    return items.filter(it => `${it.label} ${it.group || ''} ${it.path || ''}`.toLowerCase().includes(k)).slice(0, 18)
  }, [items, q])
  if (!open) return null
  return (
    <div
      className="modal-bg top"
      onMouseDown={e => { downOnBackdrop.current = e.target === e.currentTarget }}
      onClick={e => {
        if (downOnBackdrop.current && e.target === e.currentTarget) onClose()
        downOnBackdrop.current = false
      }}
    >
      <div className="modal cmd-modal" onClick={e => e.stopPropagation()}>
        <input autoFocus className="cmd-input" value={q} onChange={e => setQ(e.target.value)}
          placeholder="Tìm nhanh tỉnh/phường, cửa khẩu, vùng cước, báo giá vận chuyển… (Esc)" />
        <div className="cmd-list">
          {filtered.length === 0 && <div className="muted center" style={{ padding: 20 }}>Không có kết quả phù hợp.</div>}
          {filtered.map((it, idx) => (
            <button key={idx} type="button" className="cmd-item" onClick={() => { onNavigate(it.path); onClose() }}>
              <span style={{ display: 'inline-flex', alignItems: 'center', gap: 9 }}>
                <Icon name={it.icon || 'dashboard'} size={15} />
                <span><b>{it.label}</b><span className="muted mono" style={{ marginLeft: 8, fontSize: 11 }}>{it.path}</span></span>
              </span>
              <span className="pill">{it.group}</span>
            </button>
          ))}
        </div>
      </div>
    </div>
  )
}

export function DetailDrawer({ open, onClose, badge, title, subtitle, footer, children }) {
  const downOnBackdrop = useRef(false)
  useEffect(() => {
    if (!open) return
    const h = (e) => { if (e.key === 'Escape') onClose() }
    window.addEventListener('keydown', h)
    return () => window.removeEventListener('keydown', h)
  }, [open, onClose])
  if (!open) return null
  return (
    <div
      className="detail-drawer-backdrop"
      onMouseDown={e => { downOnBackdrop.current = e.target === e.currentTarget }}
      onClick={e => {
        if (downOnBackdrop.current && e.target === e.currentTarget) onClose()
        downOnBackdrop.current = false
      }}
    >
      <div className="detail-drawer" role="dialog" aria-modal="true" onClick={e => e.stopPropagation()}>
        <div className="detail-drawer-head">
          <div style={{ minWidth: 0, flex: 1 }}>
            {badge && <div style={{ marginBottom: 4 }}>{badge}</div>}
            <h2 className="detail-drawer-title">{title}</h2>
            {subtitle && <div className="detail-drawer-subtitle">{subtitle}</div>}
          </div>
          <button type="button" className="detail-drawer-close" onClick={onClose} aria-label="Đóng">✕</button>
        </div>
        <div className="detail-drawer-body">{children}</div>
        {footer && <div className="detail-drawer-foot">{footer}</div>}
      </div>
    </div>
  )
}
