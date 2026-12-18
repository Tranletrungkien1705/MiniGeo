import React, { useEffect, useMemo, useState } from 'react'
import { useLocation, useNavigate, useSearchParams } from 'react-router-dom'
import { api, downloadExport, exportCurrentTable, GATE_STATES, GATE_TYPES, REGIONS, SERVICE_LEVELS } from '../api'
import { Icon, Modal, Pagination } from '../components/EnterprisePrimitives'
import { Flash, stateBadgeClass } from './DirectoryPages'
import { useVinaPageExport } from '../vinacore-ui'

const EMPTY_GATE = {
  code: '', customsCode: '', name: '', gateType: 'Biên giới bộ', borderCountry: 'CN',
  provinceCode: '20', avgClearanceHours: 6, congestionDelayHours: 0, clearanceFeeVnd: 300000,
  operationalState: 'NormalOpen', alternativeGateCode: '', isActive: true
}

const EMPTY_ZONE = {
  zoneCode: '', name: '', originRegion: 'Toàn quốc', destTier: 'Nội miền', volumetricDivisor: 5000,
  baseRateVnd: 35000, perExtraKgVnd: 8000, fuelSurchargePct: 10, odaSurchargeVnd: 0,
  codFeePct: 1.2, minFeeVnd: 35000, isActive: true
}

const EMPTY_LEAD = {
  originProvinceCode: '01', destProvinceCode: '79', serviceLevel: 'Standard', borderGateCode: '',
  roadDistanceKm: 1620, terrainFactor: 1.05, cutOffTime: '16:30', minHours: 46, maxHours: 58,
  promisedDays: 3, slaPenaltyPct: 5, isActive: true
}

export function BorderGatesPage() {
  const [sp, setSp] = useSearchParams()
  const [tab, setTabState] = useState(sp.get('tab') === 'reroute' ? 'reroute' : 'gates')
  const setTab = (next) => {
    setTabState(next)
    setSp({ tab: next }, { replace: true })
  }
  useEffect(() => {
    const t = sp.get('tab')
    if (t === 'gates' || t === 'reroute') setTabState(t)
  }, [sp])
  const [provs, setProvs] = useState([])
  const [allGateCodes, setAllGateCodes] = useState([])
  const [data, setData] = useState({ items: [], total: 0, page: 1, pageSize: 15, totalPages: 1 })
  const [q, setQ] = useState('')
  const [gateType, setGateType] = useState('')
  const [stateFilter, setStateFilter] = useState('')
  const [page, setPage] = useState(1)
  const [pageSize, setPageSize] = useState(15)
  const [flash, setFlash] = useState(null)
  const [modalOpen, setModalOpen] = useState(false)
  const [editingCode, setEditingCode] = useState(null)
  const [form, setForm] = useState(EMPTY_GATE)
  const [saving, setSaving] = useState(false)

  const load = async () => {
    try {
      const r = await api.borderGates({ q, gateType, state: stateFilter, page, pageSize })
      setData(r.data)
    } catch (e) { setFlash({ ok: false, text: e.message }) }
  }

  const reloadAllGates = async () => {
    try {
      const r = await api.borderGates({ page: 1, pageSize: 200 })
      setAllGateCodes(r.data?.items || [])
    } catch (e) { setFlash({ ok: false, text: e.message }) }
  }

  useEffect(() => {
    api.provinces().then(r => setProvs(r.data || [])).catch(e => setFlash({ ok: false, text: e.message }))
    reloadAllGates()
  }, [])

  useEffect(() => { load() }, [q, gateType, stateFilter, page, pageSize])

  useVinaPageExport({
    title: tab === 'reroute' ? 'Giám sát Tắc biên & Tự động Đổi tuyến' : 'Danh mục Cửa khẩu, Cảng biển & Kho Hub',
    onExportExcel: () => tab === 'reroute'
      ? exportCurrentTable('xlsx', 'Giám sát Tắc biên và Tự động Đổi tuyến', ['Mã', 'Cửa khẩu / Cảng', 'Loại', 'Tỉnh', 'Trạng thái', 'Trễ (giờ)', 'Cửa khẩu Dự phòng'], allGateCodes.map(g => [g.code, g.name, g.gateType, g.provinceName, g.operationalState, g.congestionDelayHours, g.alternativeGateCode || '—']), 'TacBienAutoReroute')
      : exportCurrentTable('xlsx', 'Danh mục Cửa khẩu Cảng biển Hub', ['Mã', 'Mã HQ', 'Tên Cửa khẩu / Cảng', 'Loại hình', 'Quốc gia', 'Tỉnh', 'Thông quan (h)', 'Trễ (h)', 'Trạng thái'], (data.items || []).map(g => [g.code, g.customsCode || '', g.name, g.gateType, g.borderCountry || 'VN', g.provinceName, g.avgClearanceHours, g.congestionDelayHours, g.operationalState]), 'CuaKhauHub'),
    onExportPdf: () => tab === 'reroute'
      ? exportCurrentTable('pdf', 'GIÁM SÁT TẮC BIÊN & TỰ ĐỘNG ĐỔI TUYẾN', ['Mã', 'Cửa khẩu / Cảng', 'Tỉnh', 'Trạng thái', 'Trễ (h)', 'Dự phòng'], allGateCodes.map(g => [g.code, g.name, g.provinceName, g.operationalState, `+${g.congestionDelayHours}h`, g.alternativeGateCode || '—']))
      : exportCurrentTable('pdf', 'DANH MỤC CỬA KHẨU, CẢNG BIỂN & KHO HUB', ['Mã', 'Tên Cửa khẩu / Cảng', 'Loại', 'Tỉnh', 'Thông quan', 'Trễ', 'Trạng thái'], (data.items || []).map(g => [g.code, g.name, g.gateType, g.provinceName, `${g.avgClearanceHours}h`, `+${g.congestionDelayHours}h`, g.operationalState]))
  }, [tab, data, allGateCodes])

  const openCreate = () => {
    setEditingCode(null)
    setForm(EMPTY_GATE)
    setModalOpen(true)
  }

  const openEdit = (g) => {
    setEditingCode(g.code)
    setForm({
      code: g.code, customsCode: g.customsCode, name: g.name, gateType: g.gateType,
      borderCountry: g.borderCountry, provinceCode: g.provinceCode,
      avgClearanceHours: g.avgClearanceHours, congestionDelayHours: g.congestionDelayHours,
      clearanceFeeVnd: g.clearanceFeeVnd, operationalState: g.operationalState,
      alternativeGateCode: g.alternativeGateCode || '', isActive: g.isActive
    })
    setModalOpen(true)
  }

  const saveForm = async (e) => {
    e.preventDefault()
    setSaving(true)
    try {
      const payload = {
        ...form,
        avgClearanceHours: Number(form.avgClearanceHours) || 0,
        congestionDelayHours: Number(form.congestionDelayHours) || 0,
        clearanceFeeVnd: Number(form.clearanceFeeVnd) || 0
      }
      if (editingCode) {
        await api.updateBorderGate(editingCode, payload)
        setFlash({ ok: true, text: `Đã cập nhật cửa khẩu/cảng ${editingCode}.` })
      } else {
        await api.createBorderGate(payload)
        setFlash({ ok: true, text: `Đã thêm mới cửa khẩu/cảng ${payload.code}.` })
      }
      setModalOpen(false)
      load()
      reloadAllGates()
    } catch (err) {
      setFlash({ ok: false, text: err.message })
    } finally { setSaving(false) }
  }

  const quickToggle = async (g, nextState, action = null) => {
    try {
      const r = await api.toggleBorderGateState(g.code, {
        operationalState: nextState,
        congestionDelayHours: nextState === 'NormalOpen' ? 0 : (nextState === 'Congested' ? 24 : null),
        action
      })
      const res = r.data
      setFlash({
        ok: !res.rerouteSuggested,
        warn: res.rerouteSuggested,
        text: res.advisory
      })
      load()
      reloadAllGates()
    } catch (err) { setFlash({ ok: false, text: err.message }) }
  }

  const removeGate = async (g) => {
    if (!window.confirm(`Xóa cửa khẩu/cảng ${g.code} — ${g.name}?`)) return
    try {
      await api.deleteBorderGate(g.code)
      setFlash({ ok: true, text: `Đã xóa ${g.code}.` })
      load()
      reloadAllGates()
    } catch (err) { setFlash({ ok: false, text: err.message }) }
  }

  return (
    <>
      <div className="toolbar">
        <div>
          <h1>Quản trị Cửa khẩu, Cảng biển & Kho Hub Logistics</h1>
          <div className="muted">Điều phối trạng thái thông quan (Hữu Nghị, Tân Thanh, Móng Cái, Lào Cai, Cát Lái, Hải Phòng) & gợi ý Auto-Reroute tức thời.</div>
        </div>
        <div className="sp" />
        <input style={{ maxWidth: 210 }} placeholder="Tìm mã, tên, tỉnh…" value={q} onChange={e => { setQ(e.target.value); setPage(1) }} />
        <select style={{ maxWidth: 160 }} value={gateType} onChange={e => { setGateType(e.target.value); setPage(1) }}>
          <option value="">— Loại hình —</option>
          {GATE_TYPES.map(t => <option key={t} value={t}>{t}</option>)}
        </select>
        <select style={{ maxWidth: 160 }} value={stateFilter} onChange={e => { setStateFilter(e.target.value); setPage(1) }}>
          <option value="">— Trạng thái —</option>
          {GATE_STATES.map(s => <option key={s} value={s}>{s}</option>)}
        </select>
        <button type="button" className="btn sm" onClick={openCreate}>+ Thêm Cửa khẩu / Cảng</button>
      </div>

      <Flash msg={flash} onDismiss={() => setFlash(null)} />

      <div className="tab-strip">
        <button type="button" className={`tab-btn ${tab === 'gates' ? 'active' : ''}`} onClick={() => setTab('gates')}>
          Danh mục Cửa khẩu, Cảng ICD &amp; Hub ({allGateCodes.length})
        </button>
        <button type="button" className={`tab-btn ${tab === 'reroute' ? 'active' : ''}`} onClick={() => setTab('reroute')}>
          Giám sát Tắc biên &amp; Tự động Đổi tuyến ({allGateCodes.filter(g => g.operationalState !== 'NormalOpen').length} cảnh báo)
        </button>
      </div>

      {tab === 'reroute' && (
        <div className="card">
          <div className="card-header">
            <div>
              <h2 className="card-title">Trung tâm Điều phối Tắc biên &amp; Auto-Reroute (B5)</h2>
              <div className="muted">Giám sát thời gian thực cửa khẩu tắc biên / giữ hàng hải quan &amp; kích hoạt chuyển tuyến sang cửa khẩu dự phòng</div>
            </div>
          </div>
          <div className="table-wrap">
            <table>
              <thead>
                <tr><th>Cửa khẩu / Cảng</th><th>Trạng thái</th><th className="right">Trễ dự kiến</th><th>Cửa khẩu Dự phòng</th><th>Ảnh hưởng Lưu bãi</th><th className="right">Điều phối</th></tr>
              </thead>
              <tbody>
                {allGateCodes.map(g => (
                  <tr key={g.code}>
                    <td><span className="mono"><b>{g.code}</b></span> · {g.name} <div className="muted" style={{ fontSize: 11 }}>{g.gateType} · {g.provinceName}</div></td>
                    <td><span className={`badge ${stateBadgeClass(g.operationalState)}`}>{g.operationalState}</span></td>
                    <td className="right tnum" style={{ color: g.congestionDelayHours > 0 ? 'var(--err)' : 'var(--ok)', fontWeight: 700 }}>+{g.congestionDelayHours}h</td>
                    <td className="mono">{g.alternativeGateCode || '—'}</td>
                    <td>{g.congestionDelayHours >= 12 ? <span className="badge danger">Rủi ro lưu bãi cao</span> : g.congestionDelayHours > 0 ? <span className="badge warning">Cảnh báo chờ xe</span> : <span className="badge success">Thông thoáng</span>}</td>
                    <td className="right">
                      <div style={{ display: 'inline-flex', gap: 5 }}>
                        {g.operationalState === 'NormalOpen' ? (
                          <button type="button" className="btn xs warn" onClick={() => quickToggle(g, 'Congested')}>Mô phỏng Tắc (+24h)</button>
                        ) : (
                          <>
                            {g.alternativeGateCode && <button type="button" className="btn xs" onClick={() => quickToggle(g, 'Congested', 'reroute')}>Đổi tuyến → {g.alternativeGateCode}</button>}
                            <button type="button" className="btn xs ghost" onClick={() => quickToggle(g, 'NormalOpen')}>Mở thông quan</button>
                          </>
                        )}
                      </div>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </div>
      )}

      {tab === 'gates' && (
      <div className="card" style={{ padding: 0 }}>
        <div className="table-wrap" style={{ border: 'none' }}>
          <table>
            <thead>
              <tr>
                <th>Mã</th><th>Hải quan</th><th>Tên Cửa khẩu / Cảng / Hub</th><th>Loại & QG</th><th>Tỉnh/TP</th>
                <th className="right">Thông quan</th><th className="right">Trễ tắc</th><th className="right">Phí HQ (đ)</th>
                <th>Trạng thái</th><th>Dự phòng</th><th className="right">Thao tác nhanh</th>
              </tr>
            </thead>
            <tbody>
              {(data.items || []).map(g => (
                <tr key={g.code}>
                  <td className="mono"><b>{g.code}</b></td>
                  <td className="mono">{g.customsCode}</td>
                  <td><b>{g.name}</b></td>
                  <td><span>{g.gateType}</span> <span className="pill">{g.borderCountry}</span></td>
                  <td>{g.provinceName}</td>
                  <td className="right tnum">{g.avgClearanceHours}h</td>
                  <td className="right tnum" style={{ color: g.congestionDelayHours > 0 ? 'var(--err)' : 'var(--ok)', fontWeight: 700 }}>
                    {g.congestionDelayHours > 0 ? `+${g.congestionDelayHours}h` : '0h'}
                  </td>
                  <td className="right tnum">{g.clearanceFeeVnd.toLocaleString('vi-VN')}</td>
                  <td><span className={`badge ${stateBadgeClass(g.operationalState)}`}>{g.operationalState}</span></td>
                  <td className="mono">{g.alternativeGateCode || '—'}</td>
                  <td className="right">
                    <div style={{ display: 'inline-flex', gap: 4, flexWrap: 'nowrap' }}>
                      {g.operationalState === 'NormalOpen' ? (
                        <button type="button" className="btn xs warn" title="Mô phỏng tắc biên (+24h)" onClick={() => quickToggle(g, 'Congested')}>Tắc biên</button>
                      ) : (
                        <>
                          <button type="button" className="btn xs ghost" title="Mở thông quan bình thường" onClick={() => quickToggle(g, 'NormalOpen')}>Mở lại</button>
                          {g.alternativeGateCode && (
                            <button type="button" className="btn xs warn" title="Kích hoạt cảnh báo Auto-Reroute" onClick={() => quickToggle(g, 'Congested', 'reroute')}>Reroute</button>
                          )}
                        </>
                      )}
                      <button type="button" className="btn xs ghost" onClick={() => openEdit(g)}>Sửa</button>
                      <button type="button" className="btn xs danger" onClick={() => removeGate(g)}>Xóa</button>
                    </div>
                  </td>
                </tr>
              ))}
              {(!data.items || data.items.length === 0) && <tr><td colSpan={11} className="muted center" style={{ padding: 24 }}>Không có cửa khẩu/cảng phù hợp.</td></tr>}
            </tbody>
          </table>
        </div>
        <Pagination page={data.page} pageSize={pageSize} total={data.total} onPageChange={setPage} onPageSizeChange={s => { setPageSize(s); setPage(1) }} />
      </div>
      )}

      <Modal open={modalOpen} onClose={() => setModalOpen(false)}
        title={editingCode ? `Cập nhật ${editingCode}` : 'Thêm Cửa khẩu / Cảng / Kho Hub'}
        subtitle="Thông số thời gian thông quan & trạng thái được dùng trực tiếp trong bộ tính Lead-Time.">
        <form onSubmit={saveForm} className="form-grid">
          <div><label>Mã điểm *</label><input required disabled={Boolean(editingCode)} value={form.code} onChange={e => setForm({ ...form, code: e.target.value })} placeholder="VD: 20CK03" /></div>
          <div><label>Mã Chi cục HQ</label><input value={form.customsCode} onChange={e => setForm({ ...form, customsCode: e.target.value })} placeholder="VD: 11CC03" /></div>
          <div style={{ gridColumn: '1 / -1' }}><label>Tên Cửa khẩu / Cảng / Hub *</label><input required value={form.name} onChange={e => setForm({ ...form, name: e.target.value })} /></div>
          <div><label>Loại hình</label><select value={form.gateType} onChange={e => setForm({ ...form, gateType: e.target.value })}>{GATE_TYPES.map(t => <option key={t} value={t}>{t}</option>)}</select></div>
          <div><label>Quốc gia</label><input value={form.borderCountry} onChange={e => setForm({ ...form, borderCountry: e.target.value })} placeholder="CN / LA / KH / VN" /></div>
          <div><label>Tỉnh/TP trực thuộc</label><select value={form.provinceCode} onChange={e => setForm({ ...form, provinceCode: e.target.value })}>{provs.length === 0 && <option value="">— Đang tải Tỉnh/TP —</option>}{provs.map(p => <option key={p.code} value={p.code}>{p.code} — {p.name}</option>)}</select></div>
          <div><label>Trạng thái vận hành</label><select value={form.operationalState} onChange={e => setForm({ ...form, operationalState: e.target.value })}>{GATE_STATES.map(s => <option key={s} value={s}>{s}</option>)}</select></div>
          <div><label>Thông quan TB (giờ)</label><input type="number" step="0.5" min="0" value={form.avgClearanceHours} onChange={e => setForm({ ...form, avgClearanceHours: e.target.value })} /></div>
          <div><label>Trễ tắc biên (giờ)</label><input type="number" step="0.5" min="0" value={form.congestionDelayHours} onChange={e => setForm({ ...form, congestionDelayHours: e.target.value })} /></div>
          <div><label>Phí thông quan (VNĐ)</label><input type="number" step="1000" min="0" value={form.clearanceFeeVnd} onChange={e => setForm({ ...form, clearanceFeeVnd: e.target.value })} /></div>
          <div><label>Cửa khẩu dự phòng</label>
            <select value={form.alternativeGateCode} onChange={e => setForm({ ...form, alternativeGateCode: e.target.value })}>
              <option value="">— Không chọn —</option>
              {allGateCodes.filter(x => x.code !== form.code).map(x => <option key={x.code} value={x.code}>{x.code} — {x.name}</option>)}
            </select>
          </div>
          <div style={{ gridColumn: '1 / -1', display: 'flex', justifyContent: 'flex-end', gap: 8, marginTop: 8 }}>
            <button type="button" className="btn gray" onClick={() => setModalOpen(false)}>Hủy</button>
            <button type="submit" className="btn" disabled={saving}>{saving ? 'Đang lưu…' : 'Lưu cấu hình'}</button>
          </div>
        </form>
      </Modal>
    </>
  )
}

export function FreightZonesPage() {
  const [data, setData] = useState({ items: [], total: 0, page: 1, pageSize: 15, totalPages: 1 })
  const [q, setQ] = useState('')
  const [originRegion, setOriginRegion] = useState('')
  const [page, setPage] = useState(1)
  const [pageSize, setPageSize] = useState(15)
  const [flash, setFlash] = useState(null)
  const [modalOpen, setModalOpen] = useState(false)
  const [editingCode, setEditingCode] = useState(null)
  const [form, setForm] = useState(EMPTY_ZONE)
  const [saving, setSaving] = useState(false)

  const load = async () => {
    try {
      const r = await api.freightZones({ q, originRegion, page, pageSize })
      setData(r.data)
    } catch (e) { setFlash({ ok: false, text: e.message }) }
  }

  useEffect(() => { load() }, [q, originRegion, page, pageSize])

  useVinaPageExport({
    title: 'Phân vùng Giá cước Vận tải (Freight Zones Z1–Z6)',
    onExportExcel: () => exportCurrentTable(
      'xlsx',
      'Phân vùng Giá cước Vận tải Z1-Z6',
      ['Mã Zone', 'Tên Phân vùng', 'Xuất phát', 'Hạng đích', 'DIM', 'Cơ bản (đ)', 'Vượt kg (đ)', 'BAF %', 'ODA (đ)', 'COD %', 'Tối thiểu (đ)'],
      (data.items || []).map(z => [z.zoneCode, z.name, z.originRegion, z.destTier, z.volumetricDivisor, z.baseRateVnd, z.perExtraKgVnd, z.fuelSurchargePct, z.odaSurchargeVnd, z.codFeePct, z.minFeeVnd]),
      'BieuCuocZone'
    ),
    onExportPdf: () => exportCurrentTable(
      'pdf',
      'PHÂN VÙNG GIÁ CƯỚC VẬN TẢI (Z1–Z6)',
      ['Mã Zone', 'Tên Phân vùng', 'Xuất phát', 'Hạng đích', 'Cơ bản (đ)', 'Vượt kg', 'BAF %', 'ODA (đ)', 'Tối thiểu'],
      (data.items || []).map(z => [z.zoneCode, z.name, z.originRegion, z.destTier, z.baseRateVnd.toLocaleString('vi-VN'), z.perExtraKgVnd.toLocaleString('vi-VN'), `${z.fuelSurchargePct}%`, z.odaSurchargeVnd.toLocaleString('vi-VN'), z.minFeeVnd.toLocaleString('vi-VN')])
    )
  }, [data])

  const openCreate = () => { setEditingCode(null); setForm(EMPTY_ZONE); setModalOpen(true) }
  const openEdit = (z) => { setEditingCode(z.zoneCode); setForm({ ...z }); setModalOpen(true) }

  const saveForm = async (e) => {
    e.preventDefault()
    setSaving(true)
    try {
      const payload = {
        ...form,
        volumetricDivisor: Number(form.volumetricDivisor) || 5000,
        baseRateVnd: Number(form.baseRateVnd) || 0,
        perExtraKgVnd: Number(form.perExtraKgVnd) || 0,
        fuelSurchargePct: Number(form.fuelSurchargePct) || 0,
        odaSurchargeVnd: Number(form.odaSurchargeVnd) || 0,
        codFeePct: Number(form.codFeePct) || 0,
        minFeeVnd: Number(form.minFeeVnd) || 0
      }
      if (editingCode) {
        await api.updateFreightZone(editingCode, payload)
        setFlash({ ok: true, text: `Đã cập nhật vùng cước ${editingCode}.` })
      } else {
        await api.createFreightZone(payload)
        setFlash({ ok: true, text: `Đã tạo vùng cước ${payload.zoneCode}.` })
      }
      setModalOpen(false)
      load()
    } catch (err) { setFlash({ ok: false, text: err.message }) } finally { setSaving(false) }
  }

  const removeZone = async (z) => {
    if (!window.confirm(`Xóa vùng cước ${z.zoneCode}?`)) return
    try {
      await api.deleteFreightZone(z.zoneCode)
      setFlash({ ok: true, text: `Đã xóa vùng cước ${z.zoneCode}.` })
      load()
    } catch (err) { setFlash({ ok: false, text: err.message }) }
  }

  return (
    <>
      <div className="toolbar">
        <div>
          <h1>Phân vùng Giá cước Vận tải (Freight Zones Z1–Z6)</h1>
          <div className="muted">Cấu hình hệ số quy đổi DIM (5000/6000), đơn giá cơ bản, vượt cân, phụ phí nhiên liệu BAF, vùng sâu ODA và COD.</div>
        </div>
        <div className="sp" />
        <input style={{ maxWidth: 210 }} placeholder="Tìm mã Zone, tên vùng…" value={q} onChange={e => { setQ(e.target.value); setPage(1) }} />
        <select style={{ maxWidth: 165 }} value={originRegion} onChange={e => { setOriginRegion(e.target.value); setPage(1) }}>
          <option value="">— Vùng xuất phát —</option>
          <option value="Toàn quốc">Toàn quốc</option>
          <option value="Biên giới CN">Biên giới CN</option>
          {REGIONS.map(r => <option key={r} value={r}>Miền {r}</option>)}
        </select>
        <button type="button" className="btn sm" onClick={openCreate}>+ Thêm Vùng cước</button>
      </div>

      <Flash msg={flash} onDismiss={() => setFlash(null)} />

      <div className="card" style={{ padding: 0 }}>
        <div className="table-wrap" style={{ border: 'none' }}>
          <table>
            <thead>
              <tr>
                <th>Mã Zone</th><th>Tên Phân vùng Giá cước</th><th>Xuất phát</th><th>Hạng đích</th>
                <th className="right">DIM</th><th className="right">Cơ bản (đ)</th><th className="right">Vượt kg (đ)</th>
                <th className="right">BAF %</th><th className="right">ODA (đ)</th><th className="right">COD %</th>
                <th className="right">Tối thiểu</th><th>TT</th><th className="right">Thao tác</th>
              </tr>
            </thead>
            <tbody>
              {(data.items || []).map(z => (
                <tr key={z.zoneCode}>
                  <td className="mono"><b>{z.zoneCode}</b></td>
                  <td><b>{z.name}</b></td>
                  <td>{z.originRegion}</td>
                  <td>{z.destTier}</td>
                  <td className="right mono">{z.volumetricDivisor}</td>
                  <td className="right tnum"><b>{z.baseRateVnd.toLocaleString('vi-VN')}</b></td>
                  <td className="right tnum">{z.perExtraKgVnd.toLocaleString('vi-VN')}</td>
                  <td className="right tnum">{z.fuelSurchargePct}%</td>
                  <td className="right tnum">{z.odaSurchargeVnd.toLocaleString('vi-VN')}</td>
                  <td className="right tnum">{z.codFeePct}%</td>
                  <td className="right tnum">{z.minFeeVnd.toLocaleString('vi-VN')}</td>
                  <td><span className={`badge ${z.isActive ? 'success' : 'secondary'}`}>{z.isActive ? 'Active' : 'Off'}</span></td>
                  <td className="right">
                    <div style={{ display: 'inline-flex', gap: 4 }}>
                      <button type="button" className="btn xs ghost" onClick={() => openEdit(z)}>Sửa</button>
                      <button type="button" className="btn xs danger" onClick={() => removeZone(z)}>Xóa</button>
                    </div>
                  </td>
                </tr>
              ))}
              {(!data.items || data.items.length === 0) && <tr><td colSpan={13} className="muted center" style={{ padding: 24 }}>Không có vùng cước phù hợp.</td></tr>}
            </tbody>
          </table>
        </div>
        <Pagination page={data.page} pageSize={pageSize} total={data.total} onPageChange={setPage} onPageSizeChange={s => { setPageSize(s); setPage(1) }} />
      </div>

      <Modal open={modalOpen} onClose={() => setModalOpen(false)}
        title={editingCode ? `Sửa Vùng cước ${editingCode}` : 'Thêm Phân vùng Giá cước mới'}>
        <form onSubmit={saveForm} className="form-grid">
          <div><label>Mã Zone *</label><input required disabled={Boolean(editingCode)} value={form.zoneCode} onChange={e => setForm({ ...form, zoneCode: e.target.value })} placeholder="VD: Z7" /></div>
          <div style={{ gridColumn: 'span 2' }}><label>Tên Vùng cước *</label><input required value={form.name} onChange={e => setForm({ ...form, name: e.target.value })} /></div>
          <div><label>Vùng xuất phát</label><input value={form.originRegion} onChange={e => setForm({ ...form, originRegion: e.target.value })} /></div>
          <div><label>Phân hạng đích</label><input value={form.destTier} onChange={e => setForm({ ...form, destTier: e.target.value })} /></div>
          <div><label>Hệ số DIM (5000 / 6000)</label><input type="number" value={form.volumetricDivisor} onChange={e => setForm({ ...form, volumetricDivisor: e.target.value })} /></div>
          <div><label>Cước cơ bản (VNĐ)</label><input type="number" step="500" value={form.baseRateVnd} onChange={e => setForm({ ...form, baseRateVnd: e.target.value })} /></div>
          <div><label>Vượt kg (VNĐ/kg)</label><input type="number" step="500" value={form.perExtraKgVnd} onChange={e => setForm({ ...form, perExtraKgVnd: e.target.value })} /></div>
          <div><label>Phụ phí BAF (%)</label><input type="number" step="0.5" value={form.fuelSurchargePct} onChange={e => setForm({ ...form, fuelSurchargePct: e.target.value })} /></div>
          <div><label>Phụ phí ODA (VNĐ)</label><input type="number" step="1000" value={form.odaSurchargeVnd} onChange={e => setForm({ ...form, odaSurchargeVnd: e.target.value })} /></div>
          <div><label>Phí COD (%)</label><input type="number" step="0.1" value={form.codFeePct} onChange={e => setForm({ ...form, codFeePct: e.target.value })} /></div>
          <div><label>Cước tối thiểu (VNĐ)</label><input type="number" step="500" value={form.minFeeVnd} onChange={e => setForm({ ...form, minFeeVnd: e.target.value })} /></div>
          <div style={{ display: 'flex', alignItems: 'center', gap: 8, paddingTop: 18 }}>
            <input type="checkbox" id="zoneActive" checked={form.isActive} onChange={e => setForm({ ...form, isActive: e.target.checked })} />
            <label htmlFor="zoneActive" style={{ marginBottom: 0 }}>Đang kích hoạt</label>
          </div>
          <div style={{ gridColumn: '1 / -1', display: 'flex', justifyContent: 'flex-end', gap: 8, marginTop: 8 }}>
            <button type="button" className="btn gray" onClick={() => setModalOpen(false)}>Hủy</button>
            <button type="submit" className="btn" disabled={saving}>{saving ? 'Đang lưu…' : 'Lưu vùng cước'}</button>
          </div>
        </form>
      </Modal>
    </>
  )
}

export function LeadTimesPage() {
  const nav = useNavigate()
  const [sp, setSp] = useSearchParams()
  const [tab, setTabState] = useState(sp.get('tab') === 'heatmap' ? 'heatmap' : 'matrix')
  const setTab = (next) => {
    setTabState(next)
    setSp({ tab: next }, { replace: true })
  }
  useEffect(() => {
    const t = sp.get('tab')
    if (t === 'matrix' || t === 'heatmap') setTabState(t)
  }, [sp])
  const [heatmapRegion, setHeatmapRegion] = useState('ALL')
  const [allLeads, setAllLeads] = useState([])
  const [selectedCell, setSelectedCell] = useState(null)
  const [provs, setProvs] = useState([])
  const [gates, setGates] = useState([])
  const [data, setData] = useState({ items: [], total: 0, page: 1, pageSize: 15, totalPages: 1 })
  const [q, setQ] = useState('')
  const [origin, setOrigin] = useState('')
  const [dest, setDest] = useState('')
  const [serviceLevel, setServiceLevel] = useState('')
  const [page, setPage] = useState(1)
  const [pageSize, setPageSize] = useState(15)
  const [flash, setFlash] = useState(null)
  const [modalOpen, setModalOpen] = useState(false)
  const [editingId, setEditingId] = useState(null)
  const [form, setForm] = useState(EMPTY_LEAD)
  const [saving, setSaving] = useState(false)

  const load = async () => {
    try {
      const r = await api.leadTimes({ q, origin, dest, serviceLevel, page, pageSize })
      setData(r.data)
    } catch (e) { setFlash({ ok: false, text: e.message }) }
  }

  const reloadAllLeads = () => api.leadTimes({ page: 1, pageSize: 200 }).then(r => setAllLeads(r.data?.items || [])).catch(() => {})

  useEffect(() => {
    api.provinces().then(r => setProvs(r.data || [])).catch(e => setFlash({ ok: false, text: e.message }))
    api.borderGates({ page: 1, pageSize: 200 }).then(r => setGates(r.data?.items || [])).catch(e => setFlash({ ok: false, text: e.message }))
    reloadAllLeads()
  }, [])

  const heatProvs = useMemo(() => {
    const filtered = heatmapRegion === 'ALL' ? provs : provs.filter(p => p.region === heatmapRegion)
    return filtered.slice(0, 12)
  }, [provs, heatmapRegion])

  const estimateCell = (orig, dst) => {
    if (orig.code === dst.code) return { hours: 12, risk: 'low', route: null, delay: 0 }
    const direct = allLeads.find(l => l.originProvinceCode === orig.code && l.destProvinceCode === dst.code)
    if (direct) {
      const gate = gates.find(g => g.code === direct.borderGateCode)
      const delay = gate ? Number(gate.congestionDelayHours || 0) : 0
      const hrs = Number(direct.maxHours || 24) + delay
      return { hours: hrs, risk: delay > 0 || hrs > 48 ? 'high' : hrs > 28 ? 'med' : 'low', route: direct, delay }
    }
    const crossRegion = orig.region !== dst.region
    const hrs = crossRegion ? 54 : 24
    return { hours: hrs, risk: hrs > 48 ? 'high' : 'low', route: null, delay: 0 }
  }

  useEffect(() => { load() }, [q, origin, dest, serviceLevel, page, pageSize])

  useVinaPageExport({
    title: tab === 'heatmap' ? 'Heatmap Lead-Time 34×34 Tỉnh & Lưu bãi' : 'Ma trận Lead-Time & Cut-Off SLA Tuyến vận chuyển',
    onExportExcel: () => tab === 'heatmap'
      ? exportCurrentTable(
          'xlsx',
          'Heatmap Lead-Time 34x34 và Rủi ro Lưu bãi',
          ['Từ Tỉnh', ...heatProvs.map(dp => `${dp.code} ${dp.name}`)],
          heatProvs.map(op => [`${op.code} ${op.name}`, ...heatProvs.map(dp => `${estimateCell(op, dp).hours}h`)]),
          'HeatmapLeadTime'
        )
      : downloadExport(api.exportLogisticsExcelUrl(), 'MiniGeo-LogisticsMatrix.xlsx'),
    onExportPdf: () => tab === 'heatmap'
      ? exportCurrentTable(
          'pdf',
          'HEATMAP LEAD-TIME 34×34 & RỦI RO LƯU BÃI',
          ['Từ \\ Đến', ...heatProvs.map(dp => dp.code)],
          heatProvs.map(op => [`${op.code} ${op.name}`, ...heatProvs.map(dp => `${estimateCell(op, dp).hours}h`)])
        )
      : downloadExport(api.exportLogisticsPdfUrl(), 'MiniGeo-LogisticsMatrix.pdf')
  }, [tab, heatProvs, allLeads, gates])

  const openCreate = () => { setEditingId(null); setForm(EMPTY_LEAD); setModalOpen(true) }
  const openEdit = (m) => {
    setEditingId(m.id)
    setForm({
      originProvinceCode: m.originProvinceCode, destProvinceCode: m.destProvinceCode,
      serviceLevel: m.serviceLevel, borderGateCode: m.borderGateCode || '',
      roadDistanceKm: m.roadDistanceKm, terrainFactor: m.terrainFactor, cutOffTime: m.cutOffTime,
      minHours: m.minHours, maxHours: m.maxHours, promisedDays: m.promisedDays,
      slaPenaltyPct: m.slaPenaltyPct, isActive: m.isActive
    })
    setModalOpen(true)
  }

  const saveForm = async (e) => {
    e.preventDefault()
    setSaving(true)
    try {
      const payload = {
        ...form,
        roadDistanceKm: Number(form.roadDistanceKm) || 100,
        terrainFactor: Number(form.terrainFactor) || 1,
        minHours: Number(form.minHours) || 1,
        maxHours: Number(form.maxHours) || 2,
        promisedDays: Number(form.promisedDays) || 1,
        slaPenaltyPct: Number(form.slaPenaltyPct) || 0
      }
      if (editingId) {
        await api.updateLeadTime(editingId, payload)
        setFlash({ ok: true, text: `Đã cập nhật tuyến Lead-Time #${editingId}.` })
      } else {
        await api.createLeadTime(payload)
        setFlash({ ok: true, text: 'Đã thêm tuyến Lead-Time mới.' })
      }
      setModalOpen(false)
      load()
      reloadAllLeads()
    } catch (err) { setFlash({ ok: false, text: err.message }) } finally { setSaving(false) }
  }

  const removeRow = async (m) => {
    if (!window.confirm(`Xóa tuyến ${m.originProvinceName} → ${m.destProvinceName} (${m.serviceLevel})?`)) return
    try {
      await api.deleteLeadTime(m.id)
      setFlash({ ok: true, text: `Đã xóa tuyến #${m.id}.` })
      load()
      reloadAllLeads()
    } catch (err) { setFlash({ ok: false, text: err.message }) }
  }

  return (
    <>
      <div className="toolbar">
        <div>
          <h1>Ma trận Lead-Time & Cut-Off SLA Tuyến vận chuyển</h1>
          <div className="muted">Cự ly đường bộ thực tế, hệ số đèo dốc, giờ Cut-off xuất bến và cam kết SLA (D+N ngày) theo từng dịch vụ.</div>
        </div>
        <div className="sp" />
        <input style={{ maxWidth: 180 }} placeholder="Tìm tuyến, cửa khẩu…" value={q} onChange={e => { setQ(e.target.value); setPage(1) }} />
        <select style={{ maxWidth: 155 }} value={origin} onChange={e => { setOrigin(e.target.value); setPage(1) }}>
          <option value="">— Tỉnh đi —</option>
          {provs.map(p => <option key={p.code} value={p.code}>{p.code} — {p.name}</option>)}
        </select>
        <select style={{ maxWidth: 155 }} value={dest} onChange={e => { setDest(e.target.value); setPage(1) }}>
          <option value="">— Tỉnh đến —</option>
          {provs.map(p => <option key={p.code} value={p.code}>{p.code} — {p.name}</option>)}
        </select>
        <select style={{ maxWidth: 135 }} value={serviceLevel} onChange={e => { setServiceLevel(e.target.value); setPage(1) }}>
          <option value="">— Dịch vụ —</option>
          {SERVICE_LEVELS.map(s => <option key={s} value={s}>{s}</option>)}
        </select>
        <button type="button" className="btn sm" onClick={openCreate}>+ Thêm Tuyến SLA</button>
      </div>

      <Flash msg={flash} onDismiss={() => setFlash(null)} />

      <div className="tab-strip">
        <button type="button" className={`tab-btn ${tab === 'matrix' ? 'active' : ''}`} onClick={() => setTab('matrix')}>
          Danh mục Tuyến Lead-Time &amp; Cut-Off ({data.total})
        </button>
        <button type="button" className={`tab-btn ${tab === 'heatmap' ? 'active' : ''}`} onClick={() => setTab('heatmap')}>
          Heatmap Lead-Time 34×34 &amp; Rủi ro Lưu bãi (B7)
        </button>
      </div>

      {tab === 'heatmap' && (
        <div className="card">
          <div className="card-header">
            <div>
              <h2 className="card-title">Heatmap Lead-Time 34×34 Tỉnh &amp; Cảnh báo Rủi ro Lưu bãi (Demurrage Risk)</h2>
              <div className="muted">Hiển thị ma trận thời gian toàn trình (giờ) kèm cộng dồn giờ trễ tắc biên; nhấp ô để dự toán cước tuyến</div>
            </div>
            <div style={{ display: 'flex', gap: 8, alignItems: 'center', flexWrap: 'wrap' }}>
              <select style={{ width: 'auto' }} value={heatmapRegion} onChange={e => setHeatmapRegion(e.target.value)}>
                <option value="ALL">Top 12 Đầu mối Toàn quốc (34 Tỉnh)</option>
                {REGIONS.map(r => <option key={r} value={r}>Khu vực Miền {r}</option>)}
              </select>
              <span className="badge success">&le;28h An toàn</span>
              <span className="badge warning">29–48h Trung bình</span>
              <span className="badge danger">&gt;48h / Tắc biên Lưu bãi</span>
            </div>
          </div>

          <div className="table-wrap">
            <table>
              <thead>
                <tr>
                  <th>Từ \ Đến</th>
                  {heatProvs.map(dp => <th key={dp.code} className="center mono" title={dp.name}>{dp.code}</th>)}
                </tr>
              </thead>
              <tbody>
                {heatProvs.map(op => (
                  <tr key={op.code}>
                    <td style={{ whiteSpace: 'nowrap' }}><span className="mono">{op.code}</span> <b>{op.name}</b></td>
                    {heatProvs.map(dp => {
                      const cell = estimateCell(op, dp)
                      const bg = cell.risk === 'high' ? '#fee2e2' : cell.risk === 'med' ? '#fef3c7' : '#dcfce7'
                      const fg = cell.risk === 'high' ? '#991b1b' : cell.risk === 'med' ? '#92400e' : '#166534'
                      return (
                        <td
                          key={dp.code}
                          className="center tnum clickable"
                          style={{ background: bg, color: fg, fontWeight: 700, fontSize: 11.5 }}
                          title={`${op.name} → ${dp.name}: ${cell.hours}h`}
                          onClick={() => setSelectedCell({ orig: op, dst: dp, ...cell })}
                        >
                          {cell.hours}h{cell.delay > 0 ? '!' : ''}
                        </td>
                      )
                    })}
                  </tr>
                ))}
              </tbody>
            </table>
          </div>

          {selectedCell && (
            <div className="flash warn" style={{ marginTop: 12, marginBottom: 0 }}>
              <span>
                Tuyến <b>{selectedCell.orig.name} → {selectedCell.dst.name}</b>: Dự kiến <b>{selectedCell.hours} giờ</b>
                {selectedCell.delay > 0 ? ` (bao gồm +${selectedCell.delay}h trễ cửa khẩu — cảnh báo lưu bãi)` : ''}.
                {selectedCell.route ? ` Cut-off ${selectedCell.route.cutOffTime} · Cam kết D+${selectedCell.route.promisedDays} ngày.` : ''}
              </span>
              <button type="button" className="btn xs" onClick={() => nav(`/estimator?from=${encodeURIComponent(selectedCell.orig.code)}&to=${encodeURIComponent(selectedCell.dst.code)}`)}>Mở Tính Cước tuyến này →</button>
            </div>
          )}
        </div>
      )}

      {tab === 'matrix' && (
      <div className="card" style={{ padding: 0 }}>
        <div className="table-wrap" style={{ border: 'none' }}>
          <table>
            <thead>
              <tr>
                <th>Tuyến Xuất phát</th><th>Tuyến Đích</th><th>Dịch vụ</th><th>Cửa khẩu / Cảng</th>
                <th className="right">Cự ly (km)</th><th className="right">Đèo dốc</th><th>Cut-Off</th>
                <th className="right">Min–Max (h)</th><th className="right">Cam kết</th><th className="right">Phạt SLA</th>
                <th className="right">Thao tác</th>
              </tr>
            </thead>
            <tbody>
              {(data.items || []).map(m => (
                <tr key={m.id}>
                  <td><span className="mono">{m.originProvinceCode}</span> <b>{m.originProvinceName}</b></td>
                  <td><span className="mono">{m.destProvinceCode}</span> <b>{m.destProvinceName}</b></td>
                  <td><span className={`badge ${m.serviceLevel === 'Express' ? 'primary' : m.serviceLevel === 'Cold' ? 'info' : 'secondary'}`}>{m.serviceLevel}</span></td>
                  <td>{m.borderGateCode ? <span className="pill mono">{m.borderGateCode}</span> : <span className="muted">Nội địa</span>}</td>
                  <td className="right tnum">{m.roadDistanceKm.toLocaleString('vi-VN')}</td>
                  <td className="right tnum">{m.terrainFactor}×</td>
                  <td className="mono">{m.cutOffTime}</td>
                  <td className="right tnum">{m.minHours}–{m.maxHours}h</td>
                  <td className="right"><b>D+{m.promisedDays} ngày</b></td>
                  <td className="right tnum">{m.slaPenaltyPct}%</td>
                  <td className="right">
                    <div style={{ display: 'inline-flex', gap: 4 }}>
                      <button type="button" className="btn xs ghost" onClick={() => openEdit(m)}>Sửa</button>
                      <button type="button" className="btn xs danger" onClick={() => removeRow(m)}>Xóa</button>
                    </div>
                  </td>
                </tr>
              ))}
              {(!data.items || data.items.length === 0) && <tr><td colSpan={11} className="muted center" style={{ padding: 24 }}>Không có tuyến Lead-Time phù hợp.</td></tr>}
            </tbody>
          </table>
        </div>
        <Pagination page={data.page} pageSize={pageSize} total={data.total} onPageChange={setPage} onPageSizeChange={s => { setPageSize(s); setPage(1) }} />
      </div>
      )}

      <Modal open={modalOpen} onClose={() => setModalOpen(false)}
        title={editingId ? `Sửa Tuyến Lead-Time #${editingId}` : 'Thêm Tuyến Lead-Time mới'}>
        <form onSubmit={saveForm} className="form-grid">
          <div><label>Tỉnh đi</label><select value={form.originProvinceCode} onChange={e => setForm({ ...form, originProvinceCode: e.target.value })}>{provs.length === 0 && <option value="">— Đang tải Tỉnh/TP —</option>}{provs.map(p => <option key={p.code} value={p.code}>{p.code} — {p.name}</option>)}</select></div>
          <div><label>Tỉnh đến</label><select value={form.destProvinceCode} onChange={e => setForm({ ...form, destProvinceCode: e.target.value })}>{provs.length === 0 && <option value="">— Đang tải Tỉnh/TP —</option>}{provs.map(p => <option key={p.code} value={p.code}>{p.code} — {p.name}</option>)}</select></div>
          <div><label>Gói dịch vụ</label><select value={form.serviceLevel} onChange={e => setForm({ ...form, serviceLevel: e.target.value })}>{SERVICE_LEVELS.map(s => <option key={s} value={s}>{s}</option>)}</select></div>
          <div><label>Qua Cửa khẩu / Cảng</label>
            <select value={form.borderGateCode} onChange={e => setForm({ ...form, borderGateCode: e.target.value })}>
              <option value="">— Nội địa trực tiếp —</option>
              {gates.map(g => <option key={g.code} value={g.code}>{g.code} — {g.name}</option>)}
            </select>
          </div>
          <div><label>Cự ly đường bộ (km)</label><input type="number" step="0.5" value={form.roadDistanceKm} onChange={e => setForm({ ...form, roadDistanceKm: e.target.value })} /></div>
          <div><label>Hệ số địa hình / đèo</label><input type="number" step="0.01" value={form.terrainFactor} onChange={e => setForm({ ...form, terrainFactor: e.target.value })} /></div>
          <div><label>Giờ Cut-off</label><input value={form.cutOffTime} onChange={e => setForm({ ...form, cutOffTime: e.target.value })} /></div>
          <div><label>Min (giờ)</label><input type="number" step="0.5" value={form.minHours} onChange={e => setForm({ ...form, minHours: e.target.value })} /></div>
          <div><label>Max (giờ)</label><input type="number" step="0.5" value={form.maxHours} onChange={e => setForm({ ...form, maxHours: e.target.value })} /></div>
          <div><label>Cam kết giao (ngày)</label><input type="number" min="1" value={form.promisedDays} onChange={e => setForm({ ...form, promisedDays: e.target.value })} /></div>
          <div><label>Phạt trễ SLA (%)</label><input type="number" step="0.5" value={form.slaPenaltyPct} onChange={e => setForm({ ...form, slaPenaltyPct: e.target.value })} /></div>
          <div style={{ display: 'flex', alignItems: 'center', gap: 8, paddingTop: 18 }}>
            <input type="checkbox" id="ltActive" checked={form.isActive} onChange={e => setForm({ ...form, isActive: e.target.checked })} />
            <label htmlFor="ltActive" style={{ marginBottom: 0 }}>Đang kích hoạt</label>
          </div>
          <div style={{ gridColumn: '1 / -1', display: 'flex', justifyContent: 'flex-end', gap: 8, marginTop: 8 }}>
            <button type="button" className="btn gray" onClick={() => setModalOpen(false)}>Hủy</button>
            <button type="submit" className="btn" disabled={saving}>{saving ? 'Đang lưu…' : 'Lưu tuyến SLA'}</button>
          </div>
        </form>
      </Modal>
    </>
  )
}

export function EstimatorPage() {
  const loc = useLocation()
  const [provs, setProvs] = useState([])
  const [gates, setGates] = useState([])
  const [destWards, setDestWards] = useState([])
  const [form, setForm] = useState({
    originProvinceCode: '20',
    destProvinceCode: '79',
    destWardCode: '',
    borderGateCode: '20CK01',
    serviceLevel: 'Standard',
    actualWeightKg: 12,
    lengthCm: 60,
    widthCm: 40,
    heightCm: 40,
    codAmountVnd: 2500000
  })
  const [res, setRes] = useState(null)
  const [err, setErr] = useState(null)
  const [loading, setLoading] = useState(false)

  useEffect(() => {
    const sp = new URLSearchParams(loc.search)
    const f = sp.get('from')
    const t = sp.get('to')
    const initialForm = (f || t)
      ? { ...form, originProvinceCode: f || form.originProvinceCode, destProvinceCode: t || form.destProvinceCode, borderGateCode: f === '20' ? '20CK01' : '' }
      : form
    if (f || t) {
      setForm(initialForm)
    }
    calculate(initialForm)
    Promise.all([api.provinces(), api.borderGates({ page: 1, pageSize: 200 })])
      .then(([pR, gR]) => {
        setProvs(pR.data || [])
        setGates(gR.data?.items || [])
      })
      .catch(e => setErr(e.message))
  }, [])

  useEffect(() => {
    if (!form.destProvinceCode) { setDestWards([]); return }
    api.province(form.destProvinceCode)
      .then(r => setDestWards(r.data?.wards || []))
      .catch(e => setErr(e.message))
  }, [form.destProvinceCode])

  const calculate = async (override = null) => {
    const reqBody = override || form
    setLoading(true)
    try {
      const payload = {
        ...reqBody,
        destWardCode: reqBody.destWardCode || null,
        borderGateCode: reqBody.borderGateCode || null,
        actualWeightKg: Number(reqBody.actualWeightKg) || 1,
        lengthCm: Number(reqBody.lengthCm) || 0,
        widthCm: Number(reqBody.widthCm) || 0,
        heightCm: Number(reqBody.heightCm) || 0,
        codAmountVnd: Number(reqBody.codAmountVnd) || 0
      }
      const r = await api.estimateFreight(payload)
      setRes(r.data)
      setErr(null)
    } catch (e) {
      setErr(e.message)
      setRes(null)
    } finally { setLoading(false) }
  }

  const exportParams = {
    origin: form.originProvinceCode,
    dest: form.destProvinceCode,
    ward: form.destWardCode || undefined,
    gate: form.borderGateCode || undefined,
    service: form.serviceLevel,
    weight: form.actualWeightKg,
    l: form.lengthCm,
    w: form.widthCm,
    h: form.heightCm,
    cod: form.codAmountVnd
  }

  useVinaPageExport({
    title: 'Dự toán Giá cước & Lead-Time Vận tải',
    onExportExcel: () => downloadExport(api.exportEstimateExcelUrl(exportParams), `MiniGeo-BaoGia-${form.originProvinceCode}-${form.destProvinceCode}.xlsx`),
    onExportPdf: () => downloadExport(api.exportEstimatePdfUrl(exportParams), `MiniGeo-BaoGia-${form.originProvinceCode}-${form.destProvinceCode}.pdf`)
  }, [form])

  return (
    <>
      <div className="toolbar">
        <div>
          <h1>Dự toán Giá cước & Lead-Time Vận tải (Real DB Engine)</h1>
          <div className="muted">Tính trực tiếp từ bảng Biểu cước Zone, Trọng lượng quy đổi DIM, Thông quan & Tắc nghẽn Cửa khẩu, ODA và Ma trận Lead-Time.</div>
        </div>
        <div className="sp" />
      </div>

      {err && <Flash msg={{ ok: false, text: err }} onDismiss={() => setErr(null)} />}

      <div className="card">
        <form onSubmit={e => { e.preventDefault(); calculate() }} className="form-grid">
          <div>
            <label>Tỉnh xuất phát</label>
            <select value={form.originProvinceCode} onChange={e => setForm({ ...form, originProvinceCode: e.target.value })}>
              {provs.length === 0 && <option value="">— Đang tải Tỉnh/TP —</option>}
              {provs.map(p => <option key={p.code} value={p.code}>{p.code} — {p.name}</option>)}
            </select>
          </div>
          <div>
            <label>Qua Cửa khẩu / Cảng / Hub</label>
            <select value={form.borderGateCode} onChange={e => setForm({ ...form, borderGateCode: e.target.value })}>
              <option value="">— Nội địa trực tiếp —</option>
              {gates.map(g => <option key={g.code} value={g.code}>{g.code} — {g.name} [{g.operationalState}]</option>)}
            </select>
          </div>
          <div>
            <label>Tỉnh đích</label>
            <select value={form.destProvinceCode} onChange={e => setForm({ ...form, destProvinceCode: e.target.value, destWardCode: '' })}>
              {provs.length === 0 && <option value="">— Đang tải Tỉnh/TP —</option>}
              {provs.map(p => <option key={p.code} value={p.code}>{p.code} — {p.name}</option>)}
            </select>
          </div>
          <div>
            <label>Phường / Xã / Đặc khu đích (tùy chọn)</label>
            <select value={form.destWardCode} onChange={e => setForm({ ...form, destWardCode: e.target.value })}>
              <option value="">— Trung tâm tỉnh —</option>
              {destWards.map(w => <option key={w.code} value={w.code}>{w.name}{w.isRemoteOda ? ' (ODA)' : ''}</option>)}
            </select>
          </div>
          <div>
            <label>Gói dịch vụ</label>
            <select value={form.serviceLevel} onChange={e => setForm({ ...form, serviceLevel: e.target.value })}>
              {SERVICE_LEVELS.map(s => <option key={s} value={s}>{s}</option>)}
            </select>
          </div>
          <div><label>Trọng lượng thực (kg)</label><input type="number" step="0.1" min="0.1" value={form.actualWeightKg} onChange={e => setForm({ ...form, actualWeightKg: e.target.value })} /></div>
          <div><label>Dài D (cm)</label><input type="number" step="1" min="0" value={form.lengthCm} onChange={e => setForm({ ...form, lengthCm: e.target.value })} /></div>
          <div><label>Rộng R (cm)</label><input type="number" step="1" min="0" value={form.widthCm} onChange={e => setForm({ ...form, widthCm: e.target.value })} /></div>
          <div><label>Cao C (cm)</label><input type="number" step="1" min="0" value={form.heightCm} onChange={e => setForm({ ...form, heightCm: e.target.value })} /></div>
          <div><label>Tiền thu hộ COD (VNĐ)</label><input type="number" step="50000" min="0" value={form.codAmountVnd} onChange={e => setForm({ ...form, codAmountVnd: e.target.value })} /></div>
          <div style={{ display: 'flex', alignItems: 'flex-end' }}>
            <button type="submit" className="btn" style={{ width: '100%' }} disabled={loading}>
              <Icon name="calculator" size={15} /><span>{loading ? 'Đang tính…' : 'Tính Cước & Lead-Time'}</span>
            </button>
          </div>
        </form>
      </div>

      {res && (
        <>
          <div className="kpi-grid">
            <div className="kpi"><div className="kpi-label">Tổng cước dự kiến</div><div className="kpi-val" style={{ color: 'var(--brand)' }}>{res.totalFreightVnd.toLocaleString('vi-VN')} đ</div><div className="kpi-sub"><span>{res.zoneCode} · {res.serviceLevel}</span></div></div>
            <div className="kpi"><div className="kpi-label">Trọng lượng tính cước</div><div className="kpi-val">{res.chargeableKg} kg</div><div className="kpi-sub"><span>Thực {res.actualWeightKg} kg · DIM {res.volumetricKg} kg (/{res.volumetricDivisor})</span></div></div>
            <div className="kpi"><div className="kpi-label">Lead-Time thực tế</div><div className="kpi-val" style={{ color: res.congestionDelayHours > 0 ? 'var(--warn)' : 'var(--ok)' }}>{res.effectiveLeadTimeHours} giờ</div><div className="kpi-sub"><span>Chạy {res.baseTransitHours}h + HQ {res.borderClearanceHours}h + Trễ {res.congestionDelayHours}h</span></div></div>
            <div className="kpi"><div className="kpi-label">Cam kết giao hàng</div><div className="kpi-val">D+{res.promisedDeliveryDays} ngày</div><div className="kpi-sub"><span>Cự ly {res.roadDistanceKm.toLocaleString('vi-VN')} km · Cut-off {res.cutOffTime}</span></div></div>
          </div>

          {res.warnings?.length > 0 && (
            <div className="flash warn" style={{ flexDirection: 'column', alignItems: 'stretch' }}>
              <div>
                {res.warnings.map((w, i) => <div key={i}>⚠ {w}</div>)}
              </div>
              {res.alternativeRoute && (
                <div style={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between', gap: 10, marginTop: 6, flexWrap: 'wrap' }}>
                  <span><b>Đề xuất Auto-Reroute:</b> {res.alternativeRoute.alternativeGateCode} — {res.alternativeRoute.alternativeGateName} (còn {res.alternativeRoute.alternativeEffectiveHours}h)</span>
                  <button type="button" className="btn sm" onClick={() => {
                    const next = { ...form, borderGateCode: res.alternativeRoute.alternativeGateCode }
                    setForm(next)
                    calculate(next)
                  }}>Chuyển sang {res.alternativeRoute.alternativeGateCode} ngay →</button>
                </div>
              )}
            </div>
          )}

          <div className="split-grid">
            <div className="card" style={{ padding: 0 }}>
              <div className="card-header" style={{ padding: '14px 18px', marginBottom: 0 }}>
                <h2 className="card-title">Bóc tách Chi phí Vận chuyển ({res.zoneCode})</h2>
                <span className="pill">{res.zoneName}</span>
              </div>
              <div className="table-wrap" style={{ border: 'none' }}>
                <table>
                  <thead><tr><th>Khoản mục chi phí</th><th>Ghi chú tính toán</th><th className="right">Số tiền (VNĐ)</th></tr></thead>
                  <tbody>
                    <tr><td><b>Cước cơ bản (BaseFee)</b></td><td className="muted">Nấc khởi điểm theo Zone & Dịch vụ</td><td className="right tnum">{res.baseFee.toLocaleString('vi-VN')}</td></tr>
                    <tr><td><b>Cước vượt cân (ExtraKgFee)</b></td><td className="muted">Trọng lượng tính cước {res.chargeableKg} kg</td><td className="right tnum">{res.extraKgFee.toLocaleString('vi-VN')}</td></tr>
                    <tr><td><b>Phụ phí nhiên liệu (BAF)</b></td><td className="muted">Phụ phí biến động xăng dầu</td><td className="right tnum">{res.bafSurcharge.toLocaleString('vi-VN')}</td></tr>
                    <tr><td><b>Phụ phí vùng sâu / Hải đảo (ODA)</b></td><td className="muted">Phụ phí tuyến vùng xa / đặc khu</td><td className="right tnum">{res.odaSurcharge.toLocaleString('vi-VN')}</td></tr>
                    <tr><td><b>Phí thông quan Cửa khẩu / Cảng</b></td><td className="muted">{res.borderGateName || 'Không qua cửa khẩu'}</td><td className="right tnum">{res.borderClearanceFee.toLocaleString('vi-VN')}</td></tr>
                    <tr><td><b>Phí thu hộ COD</b></td><td className="muted">Tính trên giá trị thu hộ</td><td className="right tnum">{res.codFee.toLocaleString('vi-VN')}</td></tr>
                    <tr style={{ background: '#f0f9ff' }}><td><b>TỔNG CƯỚC VẬN TẢI</b></td><td className="muted">Đã gồm đầy đủ phụ phí</td><td className="right tnum"><b style={{ fontSize: 15, color: 'var(--brand)' }}>{res.totalFreightVnd.toLocaleString('vi-VN')} đ</b></td></tr>
                  </tbody>
                </table>
              </div>
            </div>

            <div className="card">
              <div className="card-header"><h2 className="card-title">Tóm tắt Hành trình & Cam kết SLA</h2><span className={`badge ${res.usedLeadTimeMatrix ? 'success' : 'info'}`}>{res.usedLeadTimeMatrix ? 'Khớp Lead-Time Matrix DB' : 'Ước tính Haversine'}</span></div>
              <div className="detail-kv-grid" style={{ border: '1px solid var(--border)', borderRadius: 8, overflow: 'hidden' }}>
                <div className="detail-kv"><div className="detail-kv-label">Điểm xuất phát</div><div className="detail-kv-val">{res.originProvinceCode} — {res.originProvinceName}</div></div>
                <div className="detail-kv"><div className="detail-kv-label">Điểm đích</div><div className="detail-kv-val">{res.destProvinceCode} — {res.destProvinceName}{res.destWardName ? ` (${res.destWardName})` : ''}</div></div>
                <div className="detail-kv"><div className="detail-kv-label">Cửa khẩu / Cảng</div><div className="detail-kv-val">{res.borderGateCode ? `${res.borderGateCode} (${res.borderGateState})` : 'Nội địa trực tiếp'}</div></div>
                <div className="detail-kv"><div className="detail-kv-label">Cự ly / Giờ Cut-off</div><div className="detail-kv-val tnum">{res.roadDistanceKm.toLocaleString('vi-VN')} km · {res.cutOffTime}</div></div>
                <div className="detail-kv"><div className="detail-kv-label">Xe chạy + Thông quan</div><div className="detail-kv-val tnum">{res.baseTransitHours}h + {res.borderClearanceHours}h</div></div>
                <div className="detail-kv"><div className="detail-kv-label">Trễ tắc biên / Hiệu lực</div><div className="detail-kv-val tnum">+{res.congestionDelayHours}h → <b>{res.effectiveLeadTimeHours}h</b></div></div>
              </div>
            </div>
          </div>
        </>
      )}
    </>
  )
}
