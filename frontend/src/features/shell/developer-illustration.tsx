// Original, decorative character based on the owner-approved visual prototype.
export function DeveloperIllustration() {
  return (
    <div className="developer-art" aria-hidden="true">
      <div className="developer-orbit" />
      <div className="developer-character">
        <div className="developer-neck" />
        <div className="developer-ear developer-ear-left" />
        <div className="developer-ear developer-ear-right" />
        <div className="developer-face">
          <div className="developer-brows">
            <i />
            <i />
          </div>
          <div className="developer-eyes">
            <i />
            <i />
          </div>
          <div className="developer-nose" />
          <div className="developer-smile" />
        </div>
        <div className="developer-hair" />
        <div className="developer-body" />
        <div className="developer-hood" />
        <div className="developer-laptop">&lt;/&gt;</div>
      </div>
      <span className="developer-tag developer-tag-top">.NET</span>
      <span className="developer-tag developer-tag-left">AI + MCP</span>
      <span className="developer-tag developer-tag-bottom">React</span>
    </div>
  );
}
