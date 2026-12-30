import { Component } from 'react'

export default class RouteErrorBoundary extends Component {
  state = { failed: false }

  static getDerivedStateFromError() {
    return { failed: true }
  }

  render() {
    if (!this.state.failed) return this.props.children
    return (
      <main className="container py-5">
        <h1>Không thể mở trang</h1>
        <button className="button-primary" type="button" onClick={() => window.location.reload()}>Tải lại trang</button>
        <a className="ms-3" href="/">Về trang chủ</a>
      </main>
    )
  }
}
