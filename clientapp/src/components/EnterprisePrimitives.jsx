import React, { useEffect, useMemo, useState } from 'react'

export function Icon({ name, size = 16 }) {
  const props = {
    width: size, height: size, viewBox: '0 0 24 24', fill: 'none',
    stroke: 'currentColor', strokeWidth: 1.9, strokeLinecap: 'round', strokeLinejoin: 'round',
    style: { flexShrink: 0 }
  }
  switch (name) {
    case 'dashboard': return <svg {...props}><rect x="3" y="3" width="7" height="9" rx="1.5"/><rect x="14" y="3" width="7" height="5" rx="1.5"/><rect x="14" y="12" width="7" height="9" rx="1.5"/><rect x="3" y="16" width="7" height="5" rx="1.5"/></svg>
    case 'globe':     return <svg {...props}><circle cx="12" cy="12" r="10"/><path d="M12 2a14.5 14.5 0 0 0 0 20 14.5 14.5 0 0 0 0-20"/><path d="M2 12h20"/></svg>
    case 'layers':    return <svg {...props}><polygon points="12 2 2 7 12 12 22 7 12 2"/><polyline points="2 17 12 22 22 17"/><polyline points="2 12 12 17 22 12"/></svg>
    case 'search':    return <svg {...props}><circle cx="11" cy="11" r="8"/><path d="m21 21-4.3-4.3"/></svg>
    case 'compass':   return <svg {...props}><circle cx="12" cy="12" r="10"/><polygon points="16.24 7.76 14.12 14.12 7.76 16.24 9.88 9.88 16.24 7.76"/></svg>
    case 'switch':    return <svg {...props}><path d="m16 3 4 4-4 4"/><path d="M20 7H4"/><path d="m8 21-4-4 4-4"/><path d="M4 17h16"/></svg>
    case 'external':  return <svg {...props}><path d="M18 13v6a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V8a2 2 0 0 1 2-2h6"/><polyline points="15 3 21 3 21 9"/><line x1="10" y1="14" x2="21" y2="3"/></svg>
    case 'chevron-left':  return <svg {...props}><polyline points="15 18 9 12 15 6"/></svg>
    case 'chevron-right': return <svg {...props}><polyline points="9 18 15 12 9 6"/></svg>
    default:          return <svg {...props}><circle cx="12" cy="12" r="9"/><path d="M12 8v4l2.5 2.5"/></svg>
  }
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
  const coords = useMemo(() => {
    try {
      const obj = typeof geojsonText === 'string' ? JSON.parse(geojsonText) : geojsonText
      return obj?.geometry?.coordinates?.[0] || []
    } catch { return [] }
  }, [geojsonText])

  if (!coords.length) {
    return (
      <div className="muted" style={{ padding: 14, textAlign: 'center' }}>
        Tọa độ trung tâm: {lat ?? '—'}, {lng ?? '—'}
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
  useEffect(() => { if (!open) setQ('') }, [open])
  const filtered = useMemo(() => {
    const k = q.trim().toLowerCase()
    if (!k) return items.slice(0, 14)
    return items.filter(it => `${it.label} ${it.group || ''} ${it.path || ''}`.toLowerCase().includes(k)).slice(0, 18)
  }, [items, q])
  if (!open) return null
  return (
    <div className="modal-bg top" onClick={onClose}>
      <div className="modal cmd-modal" onClick={e => e.stopPropagation()}>
        <input autoFocus className="cmd-input" value={q} onChange={e => setQ(e.target.value)}
          placeholder="Tìm nhanh danh mục tỉnh, chuyển đổi địa chỉ, khoảng cách… (Esc)" />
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
  useEffect(() => {
    if (!open) return
    const h = (e) => { if (e.key === 'Escape') onClose() }
    window.addEventListener('keydown', h)
    return () => window.removeEventListener('keydown', h)
  }, [open, onClose])
  if (!open) return null
  return (
    <div className="detail-drawer-backdrop" onClick={onClose}>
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
