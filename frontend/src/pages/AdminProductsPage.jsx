import { useState } from 'react'
import { ArrowDownUp, Box, Edit3, Plus, Search, Trash2, X } from 'lucide-react'
import { sampleProducts } from '../data/products'

const currency = (amount) => `${Number(amount).toLocaleString('vi-VN')}₫`
const emptyProduct = { name: '', category: 'Điện thoại', price: '', stock: '', status: 'Đang bán' }

function AdminProductsPage() {
  const [products, setProducts] = useState(() =>
    sampleProducts.map((product, index) => ({
      ...product,
      sku: `MCH-${String(index + 1).padStart(4, '0')}`,
      stock: [18, 12, 8, 24][index],
      status: 'Đang bán',
    })),
  )
  const [search, setSearch] = useState('')
  const [editingProduct, setEditingProduct] = useState(null)
  const [form, setForm] = useState(emptyProduct)
  const [modalOpen, setModalOpen] = useState(false)

  const visibleProducts = products.filter((product) =>
    `${product.name} ${product.sku} ${product.category}`.toLocaleLowerCase('vi').includes(search.toLocaleLowerCase('vi')),
  )
  const productValue = products.reduce((sum, product) => sum + product.price * product.stock, 0)

  function openCreate() {
    setEditingProduct(null)
    setForm(emptyProduct)
    setModalOpen(true)
  }

  function openEdit(product) {
    setEditingProduct(product.id)
    setForm({
      name: product.name,
      category: product.category,
      price: String(product.price),
      stock: String(product.stock),
      status: product.status,
    })
    setModalOpen(true)
  }

  function saveProduct(event) {
    event.preventDefault()
    const fields = {
      name: form.name.trim(),
      category: form.category,
      price: Number(form.price),
      stock: Number(form.stock),
      status: form.status,
    }

    if (editingProduct) {
      setProducts((current) =>
        current.map((product) => (product.id === editingProduct ? { ...product, ...fields } : product)),
      )
    } else {
      const id = `product-${Date.now()}`
      setProducts((current) => {
        const nextSkuNumber =
          Math.max(0, ...current.map((product) => Number(product.sku.split('-')[1]) || 0)) + 1
        const nextProduct = {
          ...fields,
          id,
          originalPrice: fields.price,
          sku: `MCH-${String(nextSkuNumber).padStart(4, '0')}`,
          rating: 0,
          reviews: 0,
          badge: 'Mới',
          image: sampleProducts[0].image,
        }
        return [nextProduct, ...current]
      })
    }
    setEditingProduct(null)
    setModalOpen(false)
  }

  function deleteProduct(product) {
    if (window.confirm(`Xóa “${product.name}” khỏi bản xem trước?`)) {
      setProducts((current) => current.filter((item) => item.id !== product.id))
    }
  }

  return (
    <section className="admin-page">
      <div className="container">
        <div className="admin-breadcrumb"><span>Quản trị</span><span>/</span><strong>Sản phẩm</strong></div>
        <div className="admin-title-row">
          <div><span className="eyebrow">MẠCH / ADMIN</span><h1>Quản lý sản phẩm</h1><p>Theo dõi và cập nhật danh mục sản phẩm của cửa hàng.</p></div>
          <button className="button-primary" onClick={openCreate} type="button"><Plus size={17} /> Thêm sản phẩm</button>
        </div>
        <div className="admin-notice"><span>!</span><p><strong>Bản xem trước giao diện</strong> · Dữ liệu đang lưu trong bộ nhớ trình duyệt và sẽ đặt lại khi tải lại trang. API quản trị chưa có trong backend.</p></div>
        <div className="admin-stats">
          <article><span>Tổng sản phẩm</span><strong>{products.length}</strong><small><Box size={14} /> Trong danh mục</small></article>
          <article><span>Đang kinh doanh</span><strong>{products.filter((product) => product.status === 'Đang bán').length}</strong><small className="stat-positive">+ Danh sách hoạt động</small></article>
          <article><span>Tổng tồn kho</span><strong>{products.reduce((sum, product) => sum + product.stock, 0)}</strong><small>Sản phẩm sẵn có</small></article>
          <article><span>Giá trị tồn kho</span><strong>{currency(productValue)}</strong><small>Ước tính theo giá bán</small></article>
        </div>
        <div className="admin-table-card">
          <div className="table-toolbar">
            <div><h2>Danh sách sản phẩm</h2><span>{visibleProducts.length} sản phẩm</span></div>
            <div className="table-tools">
              <label className="admin-search"><Search size={17} /><input aria-label="Tìm sản phẩm" onChange={(event) => setSearch(event.target.value)} placeholder="Tìm theo tên, mã…" value={search} /></label>
              <button aria-label="Sắp xếp sản phẩm" className="table-icon-button" type="button"><ArrowDownUp size={17} /></button>
            </div>
          </div>
          <div className="table-responsive">
            <table className="admin-table">
              <thead><tr><th><input aria-label="Chọn tất cả sản phẩm" type="checkbox" /></th><th>SẢN PHẨM</th><th>MÃ SẢN PHẨM</th><th>GIÁ BÁN</th><th>TỒN KHO</th><th>TRẠNG THÁI</th><th>THAO TÁC</th></tr></thead>
              <tbody>
                {visibleProducts.map((product) => (
                  <tr key={product.id}>
                    <td><input aria-label={`Chọn ${product.name}`} type="checkbox" /></td>
                    <td><div className="table-product"><img alt="" src={product.image} /><div><strong>{product.name}</strong><span>{product.category}</span></div></div></td>
                    <td><span className="product-sku">{product.sku}</span></td>
                    <td><strong>{currency(product.price)}</strong></td>
                    <td>{product.stock > 0 ? `${product.stock} sản phẩm` : <span className="stock-empty">Hết hàng</span>}</td>
                    <td><span className={`status-pill ${product.status === 'Đang bán' ? 'status-live' : 'status-hidden'}`}><span />{product.status}</span></td>
                    <td><div className="row-actions"><button aria-label={`Sửa ${product.name}`} onClick={() => openEdit(product)} type="button"><Edit3 size={16} /></button><button aria-label={`Xóa ${product.name}`} onClick={() => deleteProduct(product)} type="button"><Trash2 size={16} /></button></div></td>
                  </tr>
                ))}
                {!visibleProducts.length && <tr><td className="empty-table" colSpan="7">Không tìm thấy sản phẩm phù hợp.</td></tr>}
              </tbody>
            </table>
          </div>
          <div className="table-footer"><span>Hiển thị {visibleProducts.length} trong {products.length} sản phẩm</span><div><button disabled type="button">Trước</button><button className="page-number" type="button">1</button><button disabled type="button">Sau</button></div></div>
        </div>
      </div>
      {modalOpen && (
        <div aria-labelledby="product-modal-heading" aria-modal="true" className="modal-backdrop" onMouseDown={(event) => { if (event.target === event.currentTarget) setModalOpen(false) }} role="dialog">
          <form className="product-modal" onSubmit={saveProduct}>
            <div className="modal-heading"><div><span className="eyebrow">{editingProduct ? 'CẬP NHẬT THÔNG TIN' : 'MỞ RỘNG DANH MỤC'}</span><h2 id="product-modal-heading">{editingProduct ? 'Sửa sản phẩm' : 'Thêm sản phẩm mới'}</h2></div><button aria-label="Đóng" className="modal-close" onClick={() => setModalOpen(false)} type="button"><X size={20} /></button></div>
            <label className="form-field"><span>Tên sản phẩm</span><input onChange={(event) => setForm({ ...form, name: event.target.value })} placeholder="Ví dụ: iPhone 16 Pro 128GB" required value={form.name} /></label>
            <div className="modal-fields-row">
              <label className="form-field"><span>Danh mục</span><select onChange={(event) => setForm({ ...form, category: event.target.value })} value={form.category}>{['Điện thoại', 'Laptop', 'Máy tính bảng', 'Phụ kiện'].map((category) => <option key={category}>{category}</option>)}</select></label>
              <label className="form-field"><span>Trạng thái</span><select onChange={(event) => setForm({ ...form, status: event.target.value })} value={form.status}><option>Đang bán</option><option>Đang ẩn</option></select></label>
            </div>
            <div className="modal-fields-row">
              <label className="form-field"><span>Giá bán (₫)</span><input min="0" onChange={(event) => setForm({ ...form, price: event.target.value })} required type="number" value={form.price} /></label>
              <label className="form-field"><span>Số lượng tồn</span><input min="0" onChange={(event) => setForm({ ...form, stock: event.target.value })} required type="number" value={form.stock} /></label>
            </div>
            <div className="modal-actions"><button className="button-secondary" onClick={() => setModalOpen(false)} type="button">Hủy</button><button className="button-primary" type="submit">{editingProduct ? 'Lưu thay đổi' : 'Thêm sản phẩm'} <Plus size={16} /></button></div>
          </form>
        </div>
      )}
    </section>
  )
}

export default AdminProductsPage
