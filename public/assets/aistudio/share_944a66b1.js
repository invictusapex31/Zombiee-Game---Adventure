// Sharing on the page: the Share box, a visit by link, the photo preview and the daily counters. The
// game (ShareBridge.cs, by the name "Share") only hands over files; all talk with the server is here.
// What the browser keeps, in localStorage: the maker's name, the keys of the worlds shared from here,
// and the first maker of a world that was made one's own.
// Names from others are only ever put on the page as text.
window.wildshare = function (stage, canvas, server) {
  'use strict';
  var SAY = {
    network: 'No connection to the sharing server. Your world is safe here; try again in a little while.',
    unknown: 'This world isn\u2019t here. It may have been deleted, or the link is not whole.',
    hidden: 'This world is hidden while someone takes a look at it.',
    newer: 'This world was made with a newer Wildbrush. Reload the page to get the newest one.',
    'too-big': 'This world is too big to share.',
    'too-many': 'That is a lot of sharing. Please wait a while and try again.',
    busy: 'The sharing server has had enough for today. Please try again tomorrow.',
    broken: 'This world\u2019s file is damaged, so it cannot be opened or shared.',
    'wrong-key': 'This browser does not hold the key of that world.',
    keep: 'This browser could not keep the world. Nothing was replaced.'
  };
  var said = function (code) { return SAY[code] || 'Something went wrong. Please try again in a little while.'; };

  var query = new URLSearchParams(location.search);
  var id = query.get('w');
  // ?world=lighthouse-bay is a visit too; the game makes that world itself, so there is nothing to fetch.
  var bay = id === null && query.get('world') === 'lighthouse-bay';
  var visiting = id !== null || bay;
  var home = location.origin + location.pathname;
  var game = null, started = false, walking = false, stepped = false;
  var world = null, about = bay ? { name: 'Lighthouse Bay' } : null, file = null, waiting = false, ownWorld = false, keptWorld = false;
  var gathered = null, keeping = null, box = null, offering = null;

  function stored(key, otherwise) {
    try { var value = localStorage.getItem('wildbrush.' + key); return value === null ? otherwise : JSON.parse(value); }
    catch (e) { return otherwise; }
  }
  function store(key, value) {
    try { localStorage.setItem('wildbrush.' + key, JSON.stringify(value)); return true; }
    catch (e) { return false; }
  }

  function send(method, value) {
    if (!game) return;
    if (value === undefined) game.SendMessage('Share', method);
    else game.SendMessage('Share', method, value);
  }

  // Every failure becomes an Error whose message is a key of SAY.
  function ask(path, options) {
    var stop = new AbortController();
    var timer = setTimeout(function () { stop.abort(); }, 20000);
    options = options || {};
    options.signal = stop.signal;
    options.credentials = 'omit';
    return fetch(server + path, options).then(function (response) {
      if (response.ok) return response;
      return response.json().catch(function () { return {}; }).then(function (body) {
        throw new Error(body.error || (response.status === 429 ? 'too-many' : 'busy'));
      });
    }, function () { throw new Error('network'); }).finally(function () { clearTimeout(timer); });
  }

  function count(what) {
    fetch(server + '/api/count/' + what, { method: 'POST', keepalive: true, credentials: 'omit' }).catch(function () {});
  }

  function element(tag, props, children) {
    var made = document.createElement(tag);
    Object.keys(props || {}).forEach(function (key) { made[key] = props[key]; });
    (children || []).forEach(function (child) { if (child) made.appendChild(child); });
    return made;
  }
  function button(text, act, props) {
    var made = element('button', Object.assign({ type: 'button', textContent: text }, props));
    made.addEventListener('click', act);
    return made;
  }

  // ---- the corner and the title ----

  var shareButton = button('Share', openShare, { id: 'share', hidden: true });
  var mineButton = button('Make it mine', makeMine, { id: 'mine', hidden: true });
  var reportButton = button('Report', report, { id: 'report', hidden: true });
  var oldButton = button('My old world', bringBack, { id: 'old', hidden: true });
  var corner = element('div', { id: 'corner', hidden: true }, [oldButton, mineButton, reportButton, shareButton]);
  corner.appendChild(document.getElementById('full'));
  var title = element('div', { id: 'title', hidden: true }, [element('b'), element('span')]);
  stage.appendChild(title);
  stage.appendChild(corner);

  // The buttons are there whenever the mouse is free to press them.
  function arrange() {
    corner.hidden = !started || document.pointerLockElement === canvas;
    corner.classList.toggle('walking', walking); // above the game's line of keys
    shareButton.hidden = visiting;
    mineButton.hidden = !visiting;
    reportButton.hidden = !visiting || bay;
    oldButton.hidden = visiting || !keptWorld;
  }
  var fading = 0;
  document.addEventListener('pointerlockchange', function () {
    arrange();
    if (document.pointerLockElement !== canvas) send('Free');
    if (visiting && document.pointerLockElement === canvas && !fading)
      fading = setTimeout(function () { title.classList.add('gone'); }, 6000);
  });

  // ---- boxes over the game ----

  function close() {
    if (!box) return;
    box.shade.remove();
    if (box.done) box.done();
    box = null;
    send('Keys', 1);
    canvas.focus();
    wild.resume();
  }
  function open(content, props) {
    close();
    var shade = element('div', { className: 'shade' }, [element('div', Object.assign({ className: 'box' }, props), content)]);
    stage.appendChild(shade);
    box = { shade: shade };
    if (document.pointerLockElement) document.exitPointerLock();
    send('Keys', 0); // what is typed is for the page, not for the game
    wild.resume();
    return box;
  }
  document.addEventListener('keydown', function (e) { if (e.key === 'Escape') close(); });

  function copy(text, line) {
    navigator.clipboard.writeText(text).then(function () { line.textContent = 'Copied.'; },
      function () { line.textContent = 'Could not copy. Mark the link and copy it by hand.'; });
  }

  // ---- sharing ----

  var link = function (shared) { return home + '?w=' + shared; };

  function gather() {
    gathered = null;
    send('Gather'); // answers at once, into gathered
    return gathered;
  }

  function openShare() {
    if (visiting) return;
    var shares = stored('shares', []);
    var name = element('input', { maxLength: 40, placeholder: 'optional', id: 'world-name' });
    var maker = element('input', { maxLength: 40, placeholder: 'optional', id: 'maker-name', value: stored('maker', '') });
    var line = element('p', { className: 'said' });
    var result = element('div', { className: 'row', hidden: true });
    var go = button('Share this world', function () { upload(null); }, { className: 'main', id: 'share-go' });
    var list = element('ul');

    function meta(update) {
      var first = stored('first', '');
      var params = new URLSearchParams();
      // An update keeps what was there where the box is left empty.
      if (!update || name.value.trim()) params.set('name', name.value);
      if (!update || maker.value.trim()) params.set('maker', maker.value);
      params.set('first', first === maker.value.trim() ? '' : first);
      return '?' + params;
    }

    function upload(old) {
      var bytes = gather();
      if (!bytes) { line.textContent = said(); return; }
      go.disabled = true;
      line.textContent = 'Sending your world\u2026';
      store('maker', maker.value.trim());
      ask('/api/worlds' + (old ? '/' + old.id : '') + meta(old), {
        method: old ? 'PUT' : 'POST', body: bytes,
        headers: old ? { Authorization: 'Bearer ' + old.key } : {}
      }).then(function (r) { return r.json(); }).then(function (made) {
        var now = stored('shares', []);
        var entry = old || { id: made.id, key: made.key };
        entry.name = name.value.trim() || (old && old.name) || '';
        entry.day = new Date().toISOString().slice(0, 10);
        now = [entry].concat(now.filter(function (s) { return s.id !== entry.id; }));
        var held = store('shares', now);
        shares = now;
        show(entry.id);
        line.textContent = (old ? 'The link now shows this world.' : 'Your world has a link.') +
          (held ? '' : ' This browser keeps nothing, so it cannot be changed or deleted later.');
        fill();
      }).catch(function (error) {
        line.textContent = said(error.message);
      }).finally(function () { go.disabled = false; });
    }

    function show(shared) {
      var field = element('input', { readOnly: true, value: link(shared), id: 'share-link' });
      result.replaceChildren(field, button('Copy', function () { copy(field.value, line); }));
      if (navigator.share)
        result.appendChild(button('Share\u2026', function () {
          navigator.share({ title: 'Wildbrush', text: 'Walk through my world', url: field.value }).catch(function () {});
        }));
      result.hidden = false;
      field.addEventListener('focus', function () { field.select(); });
    }

    function drop(shared) {
      if (!confirm('Delete this shared world? Its link will stop working. Your own world stays.')) return;
      var forget = function () {
        shares = stored('shares', []).filter(function (s) { return s.id !== shared.id; });
        store('shares', shares);
        result.hidden = true;
        line.textContent = 'Deleted.';
        fill();
      };
      ask('/api/worlds/' + shared.id, { method: 'DELETE', headers: { Authorization: 'Bearer ' + shared.key } })
        .then(forget, function (error) {
          if (error.message === 'unknown') forget();
          else line.textContent = said(error.message);
        });
    }

    var heading = element('h3', { textContent: 'Shared from this browser' });
    function fill() {
      heading.hidden = !shares.length;
      list.replaceChildren.apply(list, shares.map(function (shared) {
        return element('li', {}, [
          element('span', { textContent: (shared.name || 'A world') + ' \u00b7 ' + shared.day, title: link(shared.id) }),
          button('Link', function () { show(shared.id); copy(link(shared.id), line); }),
          button('Update', function () {
            if (confirm('Put the world you see now under this link?')) upload(shared);
          }, { className: 'update' }),
          button('Delete', function () { drop(shared); }, { className: 'delete' })
        ]);
      }));
    }

    // A world as a file of its own: saved from here, or opened from one, which replaces the player's world
    // only after a question, and keeps the old one aside like "Make it mine".
    function saveFile() {
      var bytes = gather();
      if (!bytes) { line.textContent = said(); return; }
      var base = name.value.trim().replace(/[^\p{L}\p{N} \-]+/gu, '').replace(/ +/g, '-').slice(0, 40);
      var url = URL.createObjectURL(new Blob([bytes], { type: 'application/octet-stream' }));
      var link = element('a', { href: url, download: (base || 'wildbrush') + '.wild' });
      document.body.appendChild(link);
      link.click();
      link.remove();
      setTimeout(function () { URL.revokeObjectURL(url); }, 4000);
      line.textContent = 'Saved as a file. Open it again with \u201cOpen file\u201d.';
    }

    function chooseFile(input) {
      var chosen = input.files && input.files[0];
      input.value = '';
      if (!chosen) return;
      offering = { line: line };
      line.textContent = 'Checking the file\u2026';
      chosen.arrayBuffer().then(function (buffer) {
        var bytes = new Uint8Array(buffer), text = '';
        for (var i = 0; i < bytes.length; i += 8192) text += String.fromCharCode.apply(null, bytes.subarray(i, i + 8192));
        send('Offer', btoa(text));
      }, function () { line.textContent = said('broken'); });
    }
    var picked = element('input', { type: 'file', accept: '.wild', hidden: true });
    picked.addEventListener('change', function () { chooseFile(picked); });

    open([
      element('h2', { textContent: 'Share your world' }),
      element('p', { textContent: 'A friend who opens the link lands where you are now and can walk around. They cannot change your world.' }),
      element('label', { textContent: 'Name of the world' }, [name]),
      element('label', { textContent: 'Your maker name' }, [maker]),
      element('div', { className: 'row' }, [go, button('Close', close)]),
      element('div', { className: 'row' }, [
        button('Save as file', saveFile, { id: 'save-file' }),
        element('label', { className: 'button', textContent: 'Open file', id: 'open-file' }, [picked])
      ]),
      line, result, heading, list
    ]);
    fill();
  }

  // ---- visiting ----

  function card(message, extra) {
    var shade = element('div', { className: 'shade', id: 'visit-failed' }, [element('div', { className: 'box' }, [
      element('p', { textContent: message }),
      element('div', { className: 'row' }, [
        extra, element('a', { className: 'button', href: home, textContent: 'Paint your own world' })])
    ])]);
    shade.style.background = '#2b1a26';
    stage.appendChild(shade);
  }

  function lost(error) {
    card(said(error.message), error.message === 'network' || error.message === 'newer'
      ? button('Try again', function () { location.reload(); }) : null);
  }

  function arrive() {
    if (!waiting || !file || !game) return;
    waiting = false;
    var text = '';
    for (var i = 0; i < file.length; i += 8192) text += String.fromCharCode.apply(null, file.subarray(i, i + 8192));
    send('Visit', btoa(text));
  }

  function fetchWorld() {
    if (!/^[0-9A-Za-z]{10}$/.test(id)) return lost(new Error('unknown'));
    ask('/api/worlds/' + id).then(function (r) { return r.json(); }).then(function (described) {
      about = described;
      return ask('/api/worlds/' + id + '/file?rev=' + Number(about.rev));
    }).then(function (r) { return r.arrayBuffer(); }).then(function (bytes) {
      file = new Uint8Array(bytes);
      arrive();
    }).catch(function (error) { lost(error.message in SAY ? error : new Error('network')); });
  }

  function announce() {
    title.firstChild.textContent = about.name || 'A painted world';
    var by = about.maker ? 'by ' + about.maker : '';
    if (about.first && about.first !== about.maker) by += (by ? ' \u00b7 ' : '') + 'first made by ' + about.first;
    title.lastChild.textContent = by;
    title.hidden = false;
    var resume = document.getElementById('resume');
    resume.firstElementChild.textContent = 'Click to step in';
    resume.lastElementChild.textContent = 'WASD walks, the mouse looks, Space jumps and flies, E uses. Esc frees the mouse.';
  }

  function makeMine() {
    send('Ask');
    if (ownWorld && !confirm('This replaces the world you have painted here. It is kept aside, and \u201cMy old world\u201d brings it back.' +
        (keptWorld ? ' The older world kept there now will be gone.' : ''))) return;
    mineButton.disabled = true;
    keeping = { how: 'adopt', painted: ownWorld };
    send('Adopt');
  }

  function bringBack() {
    if (!confirm('Bring your old world back? The one you have now is kept in its place.')) return;
    keeping = { how: 'restore' };
    send('Restore');
  }

  function report() {
    if (!confirm('Report this world as something that should not be shared?')) return;
    ask('/api/worlds/' + id + '/report', { method: 'POST' }).then(function () {
      reportButton.disabled = true;
      reportButton.textContent = 'Reported, thank you';
    }, function (error) { alert(said(error.message)); });
  }

  // ---- photo ----

  function stamp(png) {
    var picture = new Image(), from = URL.createObjectURL(new Blob([png], { type: 'image/png' }));
    picture.onload = function () {
      URL.revokeObjectURL(from);
      var sheet = element('canvas', { width: picture.width, height: picture.height });
      var draw = sheet.getContext('2d');
      draw.drawImage(picture, 0, 0);
      var size = Math.round(picture.width / 62);
      var write = function () {
        draw.font = '500 ' + size + 'px Fraunces, Georgia, serif';
        draw.textAlign = 'right';
        draw.shadowColor = 'rgba(20, 10, 25, .7)';
        draw.shadowBlur = size / 4;
        draw.fillStyle = 'rgba(255, 243, 230, .92)';
        draw.fillText('Wildbrush', picture.width - size, picture.height - size);
        sheet.toBlob(preview, 'image/png');
      };
      document.fonts.load('500 ' + size + 'px Fraunces').then(write, write);
    };
    picture.src = from;
  }

  function preview(png) {
    var url = URL.createObjectURL(png);
    var two = function (n) { return (n < 10 ? '0' : '') + n; };
    var now = new Date();
    var name = 'wildbrush-' + now.getFullYear() + two(now.getMonth() + 1) + two(now.getDate()) + '-' +
      two(now.getHours()) + two(now.getMinutes()) + two(now.getSeconds()) + '.png';
    var line = element('p', { className: 'said' });
    var copier = window.ClipboardItem && navigator.clipboard && navigator.clipboard.write
      ? button('Copy', function () {
        navigator.clipboard.write([new ClipboardItem({ 'image/png': png })]).then(
          function () { line.textContent = 'Copied.'; },
          function () { line.textContent = 'Could not copy. Save it instead.'; });
      }) : null;
    var opened = open([
      element('img', { src: url, alt: 'Your photo', id: 'photo' }),
      element('div', { className: 'row' }, [
        element('a', { className: 'button main', href: url, download: name, textContent: 'Save', id: 'photo-save' }),
        copier, button('Close', close)]),
      line
    ], { className: 'box wide' });
    opened.done = function () { URL.revokeObjectURL(url); };
  }

  // ---- what the game calls (Share.jslib), and the page around it ----

  var wild = {
    visiting: visiting,
    bay: bay,
    // K in the game. Not while the game is still calling out.
    keep: function () {
      if (visiting && !mineButton.disabled) setTimeout(makeMine, 0);
    },
    resume: function () {},
    started: function () {
      started = true;
      if (visiting) {
        announce();
        if (!bay) count('visited');
      }
      arrange();
      // A visitor steps in by clicking; until then the buttons must not take the mouse.
      if (visiting) setTimeout(function () { send('Free'); }, 0);
    },
    walking: function (now) {
      walking = now;
      if (now && !visiting && !stepped) {
        stepped = true;
        count('stepped');
      }
      arrange();
    },
    instance: function (made) {
      game = made;
      arrive();
      if (visiting && started) send('Free');
    },
    awaiting: function () {
      waiting = true;
      // The answer goes back into the game, which must not be in the middle of calling out.
      setTimeout(arrive, 0);
    },
    visitFailed: function (newer) { card(said(newer ? 'newer' : 'broken')); },
    world: function (bytes) { gathered = bytes; },
    photo: stamp,
    own: function (painted, kept) {
      ownWorld = painted;
      keptWorld = kept;
      arrange();
    },
    kept: function (ok) {
      if (!ok || !keeping) {
        alert('This browser could not keep the world.');
        mineButton.disabled = false;
        return;
      }
      // An opened file has no maker or first maker of its own to keep.
      if (keeping.how === 'file') { location.replace(home); return; }
      // The first maker's name goes where its world goes.
      var first = stored('first', ''), before = stored('firstBefore', '');
      if (keeping.how === 'restore') {
        store('first', before);
        store('firstBefore', first);
      } else {
        if (keeping.painted) store('firstBefore', first);
        store('first', about.first || about.maker || '');
      }
      location.replace(home);
    },
    // A chosen file checked in the game. Its answer comes back inside a call from the game, so the
    // questions wait until that call is over.
    offered: function () {
      var shown = offering ? offering.line : null;
      setTimeout(function () {
        send('Ask');
        if (ownWorld && !confirm('This replaces the world you have painted here. It is kept aside, and \u201cMy old world\u201d brings it back.' +
            (keptWorld ? ' The older world kept there now will be gone.' : ''))) {
          if (shown) shown.textContent = 'Nothing was replaced.';
          return;
        }
        if (shown) shown.textContent = 'Opening your world\u2026';
        keeping = { how: 'file' };
        send('Replace');
      }, 0);
    },
    refused: function (reason) {
      var shown = offering ? offering.line : null;
      if (shown) shown.textContent = said(['broken', 'newer', 'keep'][reason] || 'broken');
    },
    busy: function () { return !!box; }
  };

  count('opened');
  if (id !== null) fetchWorld();
  return wild;
};
