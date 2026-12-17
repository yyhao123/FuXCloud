<script setup lang="ts">
import { DISCLOSURES, SUPPORT_EMAIL } from '../content'

// 功能三组（写/藏/读）+ 六子项：定位改版 2026-12-14，沈清和过稿
// 「修改后通过」。边界句本色呈现，一条不删。真机截图尚在准备，
// 按视觉稿 §10.3 缺图方案走纯文字行，不放假图；截图到位后在此加图列。
const groups = [
  {
    verb: '写',
    phrase: '日记写给自己看',
    items: [
      {
        tag: '加密',
        title: '正文加密，口令只有你知道。',
        body: '日记正文以你的口令派生的密钥加密存储在本机，解锁只在本机完成。',
        boundary: '附件（图片等）目前未加密，请知悉。口令忘记后正文无法恢复——没有后门，也没有找回入口。',
      },
      {
        tag: 'Markdown',
        title: 'Markdown，写得顺手',
        body: '工具栏插入图片、分割线、代码块与日期时间，附件与照片随文排版；桌面与移动端同一套文档。',
        boundary: '',
      },
      {
        tag: '记住解锁',
        title: '记住解锁，打开就能写',
        body: '可选择记住解锁，冷启动直接进入日记；手动锁定后须重新输入口令。',
        boundary: '这意味着保护强度降为锁屏级：拿到已解锁手机的人能打开时光。密码保险库永不记住解锁。',
      },
    ],
  },
  {
    verb: '藏',
    phrase: '口令与服务器收好',
    items: [
      {
        tag: '保险库',
        title: '账号口令，收进保险库。',
        body: '主口令与日记口令互不相干；复制口令后，剪贴板自动清除。',
        boundary: '忘记主口令，保险库无法恢复。',
      },
      {
        tag: 'SSH',
        title: '服务器凭据，复用保险库。',
        body: '保存常用服务器，一键连上终端；连接时才在内存中临时解密凭据。',
        boundary: '保险库上锁时，服务器列表不可见，也不能发起新连接。',
      },
    ],
  },
  {
    verb: '读',
    phrase: '本地小说慢慢读',
    items: [
      {
        tag: '阅读',
        title: 'TXT 与 EPUB，本地导入。',
        body: '书架、分页与阅读设置齐全；书只存在本机，不经过任何服务器。',
        boundary: '书籍文件本身未加密，只靠设备本身保管。',
      },
    ],
  },
]
</script>

<template>
  <section class="hero">
    <div class="container hero-inner">
      <div>
        <p class="eyebrow">本地优先的个人工具集 <span class="dim">· Android / Windows</span></p>
        <h1>你的日子和工具，<br />锁在自己手里。</h1>
        <p class="lead">
          时光从加密日记开始，如今装下了密码保险库、SSH 终端与本地小说。
          没有账号，没有云端——日记、口令和书，只存在你的设备上。
        </p>
        <div class="hero-actions">
          <router-link to="/download" class="btn btn-primary btn-large">下载时光</router-link>
          <a href="#features" class="btn btn-ghost btn-large">看看它有什么</a>
        </div>
        <p class="hero-note">无需注册，下载即用</p>
      </div>
      <figure class="phone-frame" aria-label="时光界面截图（准备中）">
        <div class="phone-screen">
          <img src="/app-icon.png" alt="时光 App 图标" width="96" height="96" />
          <p class="shot-caption">时光，装下你的日子。</p>
          <p class="shot-pending">真机截图准备中</p>
        </div>
      </figure>
    </div>
  </section>

  <section class="section">
    <div class="container">
      <div class="statement">
        <h2>你的数据，不经过我们的服务器。</h2>
        <p>
          时光没有账号体系，也没有云端。日记、保险库条目、书籍与 SSH 凭据都存在你自己的设备上；
          日记同步也只同步到你自备的 WebDAV 服务器。网站只负责把安装包递给你，仅此而已。
        </p>
      </div>
    </div>
  </section>

  <section id="features" class="section">
    <div class="container">
      <h2 class="section-title">写、藏、读，都在本地。</h2>
      <p class="section-lead">日记是核心；其余几件，是装进来的日常工具。每一件的边界，随功能一起写明。</p>
      <div v-for="g in groups" :key="g.verb" class="feature-group">
        <h3 class="feature-group-title">
          <span class="feature-verb">{{ g.verb }}</span>
          <span>{{ g.phrase }}</span>
        </h3>
        <article v-for="f in g.items" :key="f.tag" class="feature-row">
          <div class="feature-text">
            <p class="eyebrow">{{ f.tag }}</p>
            <h4>{{ f.title }}</h4>
            <p>
              {{ f.body }}<span v-if="f.boundary" class="boundary">{{ f.boundary }}</span>
            </p>
          </div>
        </article>
      </div>
    </div>
  </section>

  <section class="section">
    <div class="container">
      <div class="disclosure">
        <h2>先把边界说清楚</h2>
        <div v-for="d in DISCLOSURES" :key="d.title" class="disclosure-row">
          <h3>{{ d.title }}</h3>
          <p>{{ d.body }}</p>
        </div>
        <p class="disclosure-more">
          <router-link to="/privacy">完整说明见隐私页 →</router-link>
        </p>
      </div>

      <div class="webdav-band">
        <span class="badge badge-status">可选</span>
        <p>
          WebDAV 日记同步已上线：同步到你自备的服务器（坚果云、Nextcloud、群晖等），
          正文密文，标题与附件原文件明文，开启前逐项披露。不开启时，日记只存在本机。
        </p>
        <router-link to="/changelog">更新日志</router-link>
      </div>
    </div>
  </section>

  <section class="cta-band">
    <div class="container">
      <p class="eyebrow cta-eyebrow">时光，装下你的日子。</p>
      <h2>开始写今天这一页。</h2>
      <router-link to="/download" class="btn btn-primary btn-large">下载时光</router-link>
      <p>Android / Windows · 反馈邮箱 {{ SUPPORT_EMAIL }}</p>
    </div>
  </section>
</template>
