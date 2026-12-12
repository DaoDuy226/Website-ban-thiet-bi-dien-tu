import { ChevronRight, Sparkles } from 'lucide-react'
import { Link } from 'react-router-dom'
import { CATALOG_CATEGORIES } from '../../data/catalogData'

function CatalogHero({ activeCategory, categoryCounts, onSelectCategory, totalItems }) {
  const currentCategory = CATALOG_CATEGORIES.find((cat) => cat.slug === activeCategory)

  return (
    <section className="catalog-hero-wrap">
      <div className="catalog-container">
        <nav aria-label="Breadcrumb" className="catalog-breadcrumb">
          <Link to="/">Trang chủ</Link>
          <ChevronRight size={14} />
          <Link to="/products">Sản phẩm</Link>
          {currentCategory && (
            <>
              <ChevronRight size={14} />
              <span aria-current="page">{currentCategory.name}</span>
            </>
          )}
        </nav>

        <div className="catalog-banner">
          <div className="catalog-banner-copy">
            <span className="catalog-banner-badge">
              <Sparkles size={13} /> BỘ SƯU TẬP CÔNG NGHỆ 2026 · {totalItems} SẢN PHẨM PHÙ HỢP
            </span>
            <h1>
              {currentCategory
                ? `${currentCategory.name} chính hãng`
                : 'Khám phá thiết bị công nghệ chính hãng'}
            </h1>
            <p>
              {currentCategory
                ? `${currentCategory.tagline} — Lọc nhanh theo thương hiệu, khoảng giá và thông số kỹ thuật chuẩn xác.`
                : 'Lọc nhanh theo danh mục, thương hiệu, khoảng giá và thông số kỹ thuật · So sánh trực tiếp đến 4 thiết bị cùng lúc.'}
            </p>
          </div>

          <div className="catalog-banner-stats">
            <div className="catalog-stat-box">
              <strong>5+</strong>
              <span>Danh mục</span>
            </div>
            <div className="catalog-stat-box">
              <strong>5+</strong>
              <span>Thương hiệu</span>
            </div>
            <div className="catalog-stat-box">
              <strong>0%</strong>
              <span>Trả góp</span>
            </div>
          </div>
        </div>

        <div aria-label="Danh mục nhanh" className="catalog-quick-tabs" role="tablist">
          <button
            aria-selected={activeCategory === 'all'}
            className={`catalog-quick-tab ${activeCategory === 'all' ? 'is-active' : ''}`}
            onClick={() => onSelectCategory('all')}
            role="tab"
            type="button"
          >
            <span>Tất cả</span>
            <span className="tab-count">{categoryCounts.all ?? 0}</span>
          </button>

          {CATALOG_CATEGORIES.map((category) => (
            <button
              aria-selected={activeCategory === category.slug}
              className={`catalog-quick-tab ${activeCategory === category.slug ? 'is-active' : ''}`}
              key={category.slug}
              onClick={() => onSelectCategory(category.slug)}
              role="tab"
              type="button"
            >
              <span>{category.name}</span>
              <span className="tab-count">{categoryCounts[category.slug] ?? 0}</span>
            </button>
          ))}
        </div>
      </div>
    </section>
  )
}

export default CatalogHero
