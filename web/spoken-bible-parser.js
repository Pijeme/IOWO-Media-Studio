'use strict';

(function (root, factory) {
  if (typeof module === 'object' && module.exports) {
    module.exports = factory();
  } else {
    root.IOWOSpokenBibleParser = factory();
  }
})(typeof self !== 'undefined' ? self : this, function () {
  const BOOK_NAMES = [
    'Genesis', 'Exodus', 'Leviticus', 'Numbers', 'Deuteronomy', 'Joshua', 'Judges', 'Ruth',
    '1 Samuel', '2 Samuel', '1 Kings', '2 Kings', '1 Chronicles', '2 Chronicles', 'Ezra',
    'Nehemiah', 'Esther', 'Job', 'Psalms', 'Proverbs', 'Ecclesiastes', 'Song of Songs',
    'Isaiah', 'Jeremiah', 'Lamentations', 'Ezekiel', 'Daniel', 'Hosea', 'Joel', 'Amos',
    'Obadiah', 'Jonah', 'Micah', 'Nahum', 'Habakkuk', 'Zephaniah', 'Haggai', 'Zechariah', 'Malachi',
    'Matthew', 'Mark', 'Luke', 'John', 'Acts', 'Romans', '1 Corinthians', '2 Corinthians',
    'Galatians', 'Ephesians', 'Philippians', 'Colossians', '1 Thessalonians', '2 Thessalonians',
    '1 Timothy', '2 Timothy', 'Titus', 'Philemon', 'Hebrews', 'James', '1 Peter', '2 Peter',
    '1 John', '2 John', '3 John', 'Jude', 'Revelation'
  ];

  // Comprehensive English, Tagalog, Cebuano, and common Whisper mishearing aliases (1..66)
  const BOOK_ALIASES = {
    1: ['genesis', 'gen', 'henesis'],
    2: ['exodus', 'exodo', 'exo', 'ex'],
    3: ['leviticus', 'levitico', 'levitiko', 'lev'],
    4: ['numbers', 'mga bilang', 'bilang', 'numeros', 'mga numero', 'num'],
    5: ['deuteronomy', 'deuteronomio', 'deut'],
    6: ['joshua', 'yoshua', 'josue', 'hosue', 'josh'],
    7: ['judges', 'mga hukom', 'hukom', 'mga maghuhukom', 'maghuhukom', 'judg'],
    8: ['ruth', 'rut'],
    9: ['1 samuel', '1 sam', '1 sa'],
    10: ['2 samuel', '2 sam', '2 sa'],
    11: ['1 kings', '1 mga hari', '1 hari', '1 kgs', '1 ki'],
    12: ['2 kings', '2 mga hari', '2 hari', '2 kgs', '2 ki'],
    13: ['1 chronicles', '1 mga cronica', '1 mga cronicas', '1 mga kronika', '1 cronica', '1 chr'],
    14: ['2 chronicles', '2 mga cronica', '2 mga cronicas', '2 mga kronika', '2 cronica', '2 chr'],
    15: ['ezra', 'esdras', 'ezr'],
    16: ['nehemiah', 'nehemias', 'neh'],
    17: ['esther', 'ester', 'est'],
    18: ['job', 'hob'],
    19: ['psalms', 'psalm', 'palms', 'palm', 'salms', 'sams', 'sam s', 'psalm s', 'salmo', 'salmos', 'mga salmo', 'mga awit', 'awit', 'psa', 'ps'],
    20: ['proverbs', 'proverb', 'mga kawikaan', 'kawikaan', 'panultihon', 'mga panultihon', 'prov'],
    21: ['ecclesiastes', 'ecclesiastis', 'eclesiastes', 'mangangaral', 'eccl'],
    22: ['song of songs', 'song of solomon', 'awit ng mga awit', 'awit ni salomon', 'canticles'],
    23: ['isaiah', 'isaias', 'isaya', 'isa'],
    24: ['jeremiah', 'jeremias', 'heremias', 'hiremias', 'jer'],
    25: ['lamentations', 'panaghoy', 'mga panaghoy', 'pagbangotan', 'lam'],
    26: ['ezekiel', 'ezequiel', 'esekiel', 'ezek'],
    27: ['daniel', 'dan'],
    28: ['hosea', 'oseas', 'hos'],
    29: ['joel', 'hoel'],
    30: ['amos'],
    31: ['obadiah', 'obadias', 'abdias', 'obad'],
    32: ['jonah', 'jonas', 'honas', 'jon'],
    33: ['micah', 'mikas', 'miqueas', 'mic'],
    34: ['nahum', 'nah'],
    35: ['habakkuk', 'habakuk', 'habacuc', 'hab'],
    36: ['zephaniah', 'sofonias', 'zeph'],
    37: ['haggai', 'hageo', 'hag'],
    38: ['zechariah', 'zacarias', 'sakarias', 'zakaria', 'sakaria', 'zacharia', 'zachariah', 'zacariah', 'zech'],
    39: ['malachi', 'malakias', 'malaquias', 'mal'],
    40: ['matthew', 'mateo', 'mathew', 'matyu', 'matkyu', 'matt', 'mt'],
    41: ['mark', 'marcos', 'markos', 'mrk', 'mk'],
    42: ['luke', 'lucas', 'lukas', 'lk'],
    43: ['john', 'juan', 'huan', 'jn'],
    44: ['acts', 'acts of the apostles', 'mga gawa', 'gawa', 'mga gawa ng mga apostol', 'mga buhat', 'buhat', 'bukat', 'muhat', 'mga buhat sa mga apostoles'],
    45: ['romans', 'roman', 'roma', 'mga taga roma', 'taga roma', 'rom'],
    46: ['1 corinthians', '1 corinthian', '1 corinto', '1 mga taga corinto', '1 taga corinto', '1 cor'],
    47: ['2 corinthians', '2 corinthian', '2 corinto', '2 mga taga corinto', '2 taga corinto', '2 cor'],
    48: ['galatians', 'galatian', 'galacia', 'galasya', 'mga taga galacia', 'taga galacia', 'gal'],
    49: ['ephesians', 'ephesian', 'efeso', 'epeso', 'hipeso', 'iveso', 'mga taga efeso', 'taga efeso', 'eph'],
    50: ['philippians', 'philippian', 'philippines', 'filipos', 'pilipos', 'mga taga filipos', 'taga filipos', 'phil'],
    51: ['colossians', 'colossian', 'collisions', 'colosas', 'kolosas', 'mga taga colosas', 'taga colosas', 'col'],
    52: ['1 thessalonians', '1 thessalonian', '1 tesalonica', '1 tesalonika', '1 mga taga tesalonica', '1 thess'],
    53: ['2 thessalonians', '2 thessalonian', '2 tesalonica', '2 tesalonika', '2 mga taga tesalonica', '2 thess'],
    54: ['1 timothy', '1 timoteo', '1 tim'],
    55: ['2 timothy', '2 timoteo', '2 tim'],
    56: ['titus', 'tito', 'tit'],
    57: ['philemon', 'filemon', 'pilemon', 'phlm'],
    58: ['hebrews', 'hebrew', 'mga hebreo', 'hebreo', 'hebreohanon', 'mga hebreohanon', 'heb'],
    59: ['james', 'santiago', 'santyago', 'jas'],
    60: ['1 peter', '1 pedro', '1 pet'],
    61: ['2 peter', '2 pedro', '2 pet'],
    62: ['1 john', '1 juan', '1 jn'],
    63: ['2 john', '2 juan', '2 jn'],
    64: ['3 john', '3 juan', '3 jn'],
    65: ['jude', 'judas', 'hudas'],
    66: ['revelation', 'revelations', 'pahayag', 'ang pahayag', 'pinadayag', 'ang pinadayag', 'gipadayag', 'apocalipsis', 'bugna', 'rev']
  };

  // Build normalized alias lookup (lowercase, single spaces, no hyphens/punctuation)
  const ALIAS_MAP = new Map();
  for (const [idStr, list] of Object.entries(BOOK_ALIASES)) {
    const id = Number(idStr);
    for (const raw of list) {
      const key = raw.toLowerCase().replace(/[-.]+/g, ' ').replace(/\s+/g, ' ').trim();
      ALIAS_MAP.set(key, id);
    }
  }

  // Spoken ordinal prefixes for numbered books (1/2/3 Samuel, Kings, Chronicles, Corinthians, Thessalonians, Timothy, Peter, John)
  const ORDINAL_MAP = {
    'first': '1', '1st': '1', 'i': '1', 'una': '1', 'unang': '1', 'ikaisa': '1', 'panguna': '1', 'uno': '1',
    'second': '2', '2nd': '2', 'ii': '2', 'ikalawa': '2', 'ikalawang': '2', 'pangalawa': '2', 'ikaduha': '2', 'ikaduhang': '2', 'dos': '2',
    'third': '3', '3rd': '3', 'iii': '3', 'ikatlo': '3', 'ikatlong': '3', 'pangatlo': '3', 'ikatulo': '3', 'ikatulong': '3', 'tres': '3'
  };

  // Numbered book root words so "first corinthians" -> "1 corinthians", "unang juan" -> "1 john"
  const NUMBERED_ROOTS = new Set([
    'samuel', 'sam', 'sa', 'kings', 'hari', 'mga', 'kgs', 'ki',
    'chronicles', 'cronica', 'cronicas', 'kronika', 'chr',
    'corinthians', 'corinthian', 'corinto', 'cor',
    'thessalonians', 'thessalonian', 'tesalonica', 'tesalonika', 'thess',
    'timothy', 'timoteo', 'tim',
    'peter', 'pedro', 'pet',
    'john', 'juan', 'jn'
  ]);

  // Spoken number words across English, Tagalog, Cebuano, and Spanish-Filipino
  const UNITS = {
    'zero': 0, 'sero': 0,
    'one': 1, 'isa': 1, 'usa': 1, 'uno': 1,
    'two': 2, 'dalawa': 2, 'duha': 2, 'dos': 2,
    'three': 3, 'tatlo': 3, 'tulo': 3, 'tres': 3, 'thres': 3, 'tress': 3, 'trace': 3,
    'four': 4, 'apat': 4, 'upat': 4, 'kwatro': 4, 'cuatro': 4, 'quatro': 4,
    'five': 5, 'lima': 5, 'singko': 5, 'cinco': 5, 'sinko': 5,
    'six': 6, 'anim': 6, 'unom': 6, 'sais': 6, 'seis': 6, 'says': 6, 'saiz': 6, 'seiz': 6, 'size': 6,
    'seven': 7, 'pito': 7, 'syete': 7, 'siyete': 7, 'siete': 7, 'sete': 7,
    'eight': 8, 'walo': 8, 'otso': 8, 'otsu': 8, 'ocho': 8, 'otcho': 8, 'osso': 8,
    'nine': 9, 'siyam': 9, 'nwebe': 9, 'nuwebe': 9, 'nueve': 9,
    'ten': 10, 'sampu': 10, 'napulo': 10, 'dyes': 10, 'diyes': 10, 'diez': 10,
    'eleven': 11, 'onse': 11, 'once': 11,
    'twelve': 12, 'dose': 12, 'doce': 12, 'dosi': 12,
    'thirteen': 13, 'trese': 13, 'trece': 13, 'tresi': 13,
    'fourteen': 14, 'katorse': 14, 'catorce': 14, 'katorsi': 14,
    'fifteen': 15, 'kinse': 15, 'quince': 15, 'kinsi': 15,
    'sixteen': 16, 'disisais': 16, 'desisais': 16, 'disiseys': 16, 'dieciseis': 16, 'dysisaes': 16, 'disisays': 16, 'desisays': 16, 'disisaes': 16,
    'seventeen': 17, 'disisyete': 17, 'desisyete': 17, 'disisiyete': 17, 'diecisiete': 17, 'dysisyete': 17, 'disisete': 17, 'desisete': 17,
    'eighteen': 18, 'disiotso': 18, 'desiotso': 18, 'disiyotso': 18, 'dieciocho': 18, 'dysiotso': 18,
    'nineteen': 19, 'disinwebe': 19, 'desinwebe': 19, 'disinuwebe': 19, 'diecinueve': 19, 'dysinwebe': 19
  };

  const TENS = {
    'twenty': 20, 'bente': 20, 'baynte': 20, 'beinte': 20, 'veinte': 20, 'dalawampu': 20, 'kaluhaan': 20,
    'thirty': 30, 'trenta': 30, 'treinta': 30, 'tatlumpu': 30, 'katloan': 30,
    'forty': 40, 'fourty': 40, 'kwarenta': 40, 'cuarenta': 40, 'apatnapu': 40, 'kapatan': 40,
    'fifty': 50, 'singkwenta': 50, 'cincuenta': 50, 'limampu': 50, 'kaliman': 50,
    'sixty': 60, 'sesenta': 60, 'animnapu': 60,
    'seventy': 70, 'setenta': 70, 'pitumpu': 70,
    'eighty': 80, 'otsenta': 80, 'walumpu': 80,
    'ninety': 90, 'nobenta': 90, 'siyamnapu': 90
  };

  function stripDiacritics(str) {
    return str.normalize('NFD').replace(/[\u0300-\u036f]/g, '');
  }

  function normalizeText(raw) {
    let s = stripDiacritics(String(raw || '')).toLowerCase();
    // Preserve colons and dashes for explicit written forms like 3:16-18 or 23-1
    s = s.replace(/[–—]/g, '-');
    // Convert possessive "'s" to "s" so "Sam's 23-1" -> "sams 23-1" -> Psalms 23:1
    s = s.replace(/['’]s\b/g, 's');
    // Separate punctuation except : and - between digits
    s = s.replace(/(\d)\s*:\s*(\d)/g, '$1:$2');
    s = s.replace(/(\d)\s*-\s*(\d)/g, '$1-$2');
    s = s.replace(/[,;!?()"'“”‘’]/g, ' ');
    // Remove periods that are not decimal
    s = s.replace(/\./g, ' ');
    // Replace remaining hyphens between letters with spaces (e.g., taga-corinto -> taga corinto, kalim-an -> kaliman)
    s = s.replace(/([a-z])-([a-z])/g, '$1 $2');
    // Fix Whisper splitting "bersikulo + number" into "verse kulo<num>" / "verse colo<num>" (e.g. kulosingko, kolokuno, koluotso)
    s = s.replace(/\b(?:kulo|kolo|colo|kolok|kolu|kulu)(uno|dos|tres|kwatro|kuatro|singko|sais|syete|siete|otso|osso|nwebe|dyes|onse|dose|trese|katorse|kinse|disi[a-z]+)\b/g, 'kulo $1');
    // Fix Whisper gluing "versikulo/bersikulo + number" (e.g. versikuludyes, bersikolodisisais)
    s = s.replace(/\b(?:versikulo|versikulu|versikolo|versiculo|bersikulo|bersikulu|bersikolo|bersiculo)(uno|dos|tres|kwatro|kuatro|singko|sais|syete|siete|otso|osso|nwebe|dyes|diyes|onse|dose|trese|katorse|kinse|disi[a-z]+|\d+)\b/g, 'versikulo $1');
    // Fix Whisper hearing "bersikulo dyes" as "versiculo jazz/jess" / "bersikologis" / "versikologes"
    s = s.replace(/\b(versikulo|versiculo|bersikulo|bersikolo)\s+(?:jazz|jess|jes)\b/g, '$1 10');
    s = s.replace(/\b(?:bersikologis|versikologes|versikologis|bersikologes)\b/g, 'versikulo 10');
    // Fix Whisper splitting "sais" into "sa is"
    s = s.replace(/\bsa is\b/g, 'sais');
    // Collapse spaces
    s = s.replace(/\s+/g, ' ').trim();
    return s;
  }

  function normalizeBookOrdinals(tokens) {
    const out = [];
    for (let i = 0; i < tokens.length; i++) {
      const tok = tokens[i];
      const next = tokens[i + 1];
      if (ORDINAL_MAP[tok] && next && NUMBERED_ROOTS.has(next)) {
        out.push(ORDINAL_MAP[tok]);
      } else {
        out.push(tok);
      }
    }
    return out;
  }

  // Parse a spoken number starting at tokens[idx]. Returns { value, consumed } or null.
  function parseSpokenNumber(tokens, idx) {
    if (idx >= tokens.length) return null;
    const t0 = tokens[idx];

    // Already a plain integer
    if (/^\d{1,3}$/.test(t0)) {
      const v = Number(t0);
      if (v >= 1 && v <= 176) return { value: v, consumed: 1 };
      return null;
    }

    // "one hundred ..." or "a hundred ..." or "hundred ..."
    if ((t0 === 'one' || t0 === 'a' || t0 === 'isang' || t0 === 'usa') && tokens[idx + 1] === 'hundred') {
      let total = 100;
      let consumed = 2;
      if (tokens[idx + consumed] === 'and' || tokens[idx + consumed] === 'at' || tokens[idx + consumed] === 'ug') {
        consumed++;
      }
      const rem = parseSubHundred(tokens, idx + consumed);
      if (rem) {
        total += rem.value;
        consumed += rem.consumed;
      }
      if (total <= 176) return { value: total, consumed };
      return null;
    }
    if (t0 === 'hundred') {
      let total = 100;
      let consumed = 1;
      if (tokens[idx + consumed] === 'and') consumed++;
      const rem = parseSubHundred(tokens, idx + consumed);
      if (rem) {
        total += rem.value;
        consumed += rem.consumed;
      }
      if (total <= 176) return { value: total, consumed };
      return null;
    }

    return parseSubHundred(tokens, idx);
  }

  function parseSubHundred(tokens, idx) {
    if (idx >= tokens.length) return null;
    const t0 = tokens[idx];

    // Tagalog teens: "labing isa" .. "labing siyam", "labindalawa" etc.
    if (t0 === 'labing' || t0 === 'labin' || t0 === 'labim') {
      const u = UNITS[tokens[idx + 1]];
      if (u >= 1 && u <= 9) return { value: 10 + u, consumed: 2 };
    }
    const tlTeens = {
      'labingisa': 11, 'labindalawa': 12, 'labintatlo': 13, 'labingapat': 14,
      'labinlima': 15, 'labinganim': 16, 'labimpito': 17, 'labingwalo': 18, 'labinsiyam': 19
    };
    if (tlTeens[t0]) return { value: tlTeens[t0], consumed: 1 };

    // Cebuano teens: "napulo ug usa" .. "napulo ug siyam"
    if (t0 === 'napulo' && (tokens[idx + 1] === 'ug' || tokens[idx + 1] === 'og')) {
      const u = UNITS[tokens[idx + 2]];
      if (u >= 1 && u <= 9) return { value: 10 + u, consumed: 3 };
    }

    // Tens + optional connector ("y", "at", "ug", "og", "t") + unit (1..9)
    if (TENS[t0] !== undefined) {
      let val = TENS[t0];
      let consumed = 1;
      let nextIdx = idx + 1;
      if (tokens[nextIdx] === 'y' || tokens[nextIdx] === 'i' || tokens[nextIdx] === 'at' || tokens[nextIdx] === 'ug' || tokens[nextIdx] === 'og' || tokens[nextIdx] === 't') {
        nextIdx++;
      }
      const u = UNITS[tokens[nextIdx]];
      if (u !== undefined && u >= 1 && u <= 9) {
        val += u;
        consumed = (nextIdx - idx) + 1;
      }
      return { value: val, consumed };
    }

    // Units & teens (1..19)
    if (UNITS[t0] !== undefined && UNITS[t0] >= 1) {
      return { value: UNITS[t0], consumed: 1 };
    }

    return null;
  }

  // Clear, dedicated keyword sets for Chapter, Verse, Range, and Natural Speech Fillers
  const CHAPTER_WORDS = new Set([
    'chapter', 'chapters', 'chap', 'ch', 'subchapter', 'sachapter', 'scepter',
    'kapitulo', 'kapitolo', 'kapitolu', 'kapitul', 'kapitolok', 'capitulo', 'capitolo', 'capitol', 'kabanata', 'kap'
  ]);
  const VERSE_WORDS = new Set([
    'verse', 'verses', 'vers', 'ver', 'vs', 'v', 'vv', 'subverse', 'saverse', 'savers',
    'bersikulo', 'bersikolo', 'bersikulu', 'bersicolo', 'bersiculo', 'birsikulo', 'birsicolo',
    'versikulo', 'versikolo', 'versikulu', 'versikul', 'bersikul', 'versiculo', 'versicolo', 'versico', 'versaculo', 'perciculo',
    'kulo', 'kolo', 'colo', 'talata', 'talatang', 'mga'
  ]);
  const RANGE_WORDS = new Set([
    'to', 'through', 'thru', 'until',
    'hanggang', 'anggang', 'honggang', 'hangar', 'hangtod', 'hangtodin', 'hangtun', 'hangtul', 'hantud', 'hantod', 'antod', 'hangto', 'hangton', 'kantun', 'sanctun', 'sancton', 'ngadto', 'gang'
  ]);
  // Harmless preaching words that may appear between book -> chapter -> verse
  const BRIDGE_WORDS = new Set([
    'and', 'at', 'ug', 'og', 'the', 'ng', 'sa', 'ang', 'in', 'from', 'na', 'po', 'ni',
    'please', 'turn', 'to', 'let', 'us', 'lets', 'read', 'open', 'look', 'go', 'basahin', 'basa'
  ]);

  // Build sorted list of alias token arrays (longest first for greedy matching)
  const SORTED_ALIASES = Array.from(ALIAS_MAP.entries())
    .map(([key, bookId]) => ({ tokens: key.split(' '), bookId, key }))
    .sort((a, b) => b.tokens.length - a.tokens.length || b.key.length - a.key.length);

  // Bare numbered-book roots -> possible book IDs so if active context is already "2 Timothy" and next chunk says "Timothy 1.7", it resolves to 2 Timothy 1:7
  const BARE_NUMBERED_BOOKS = {
    'samuel': [9, 10], 'kings': [11, 12], 'chronicles': [13, 14],
    'corinthians': [46, 47], 'corinto': [46, 47],
    'thessalonians': [52, 53], 'tesalonica': [52, 53],
    'timothy': [54, 55], 'timoteo': [54, 55],
    'peter': [60, 61], 'pedro': [60, 61]
  };

  function matchBookAt(tokens, idx, activeBookId) {
    for (const entry of SORTED_ALIASES) {
      const len = entry.tokens.length;
      if (idx + len > tokens.length) continue;
      let ok = true;
      for (let j = 0; j < len; j++) {
        if (tokens[idx + j] !== entry.tokens[j]) {
          ok = false;
          break;
        }
      }
      if (ok) {
        return { book: entry.bookId, consumed: len, matched: entry.key };
      }
    }
    // Fallback: bare numbered book name matching active numbered book context (e.g. "Timothy 1.7" right after "2 Timothy 1")
    if (activeBookId && BARE_NUMBERED_BOOKS[tokens[idx]] && BARE_NUMBERED_BOOKS[tokens[idx]].includes(activeBookId)) {
      return { book: activeBookId, consumed: 1, matched: tokens[idx] };
    }
    return null;
  }

  function isChapterKeyword(tok, allowAfterFallback) {
    if (!tok) return false;
    if (CHAPTER_WORDS.has(tok)) return true;
    // Whisper sometimes hears "chapter" as "after" right after a book or when expecting a chapter
    if (allowAfterFallback && tok === 'after') return true;
    return false;
  }

  function isVerseKeyword(tokens, idx) {
    const tok = tokens[idx];
    if (!tok) return false;
    if (tok === 'mga') {
      return !!(tokens[idx + 1] && VERSE_WORDS.has(tokens[idx + 1]) && tokens[idx + 1] !== 'mga');
    }
    return VERSE_WORDS.has(tok);
  }

  function skipKeywords(tokens, idx, checkFn) {
    let i = idx;
    while (i < tokens.length && checkFn(tokens, i)) {
      i += (tokens[i] === 'mga' ? 2 : 1);
    }
    return i;
  }

  // Skip up to maxSkip harmless bridge words when looking ahead for chapter/verse keywords
  function skipBridgeWords(tokens, idx, maxSkip) {
    let i = idx;
    let skipped = 0;
    while (i < tokens.length && skipped < maxSkip && BRIDGE_WORDS.has(tokens[i])) {
      i++;
      skipped++;
    }
    return i;
  }

  // Parse chapter:verse(-end) or spoken chapter + verse starting right after a book name
  function parseRefNumbersAfterBook(tokens, startIdx) {
    let i = startIdx;
    // Allow up to 2 harmless filler words before a number or chapter keyword (e.g. "John, please chapter 3")
    const afterBridge = skipBridgeWords(tokens, i, 2);
    if (afterBridge > i && (isChapterKeyword(tokens[afterBridge], true) || /^\d/.test(tokens[afterBridge] || ''))) {
      i = afterBridge;
    }

    // Case 1: Written colon form like "3:16" or "3:16-18" or "3:16-4:2"
    if (i < tokens.length && /^\d{1,3}:\d{1,3}(?:-\d{1,3}(?::\d{1,3})?)?$/.test(tokens[i])) {
      const m = tokens[i].match(/^(\d{1,3}):(\d{1,3})(?:-(\d{1,3})(?::(\d{1,3}))?)?$/);
      const chapter = Number(m[1]);
      const start = Number(m[2]);
      let endChapter = chapter;
      let end = start;
      if (m[4]) {
        endChapter = Number(m[3]);
        end = Number(m[4]);
      } else if (m[3]) {
        end = Number(m[3]);
      }
      let nextIdx = i + 1;
      if (!m[3]) {
        const range = parseTrailingRange(tokens, nextIdx);
        if (range) {
          end = range.end;
          nextIdx = range.nextIdx;
        }
      }
      return { chapter, start, endChapter, end, chapterOnly: false, nextIdx };
    }

    // Case 1b: Whisper hyphenated chapter-verse like "Salmo 23-1", "John 3-16", "Salmo 23-1-6"
    if (i < tokens.length && /^\d{1,3}-\d{1,3}(?:-\d{1,3})?$/.test(tokens[i])) {
      const parts = tokens[i].split('-').map(Number);
      const chapter = parts[0];
      const start = parts[1];
      let end = parts.length >= 3 && parts[2] >= start ? parts[2] : start;
      let nextIdx = i + 1;
      if (parts.length === 2) {
        const range = parseTrailingRange(tokens, nextIdx);
        if (range && range.end >= start) {
          end = range.end;
          nextIdx = range.nextIdx;
        }
      }
      return { chapter, start, endChapter: chapter, end, chapterOnly: false, nextIdx };
    }

    // Case 1c: Whisper merged 3-to-5 digit spoken chapter+verse like "John 316", "Psalm 231", "Romans 828"
    if (i < tokens.length && /^\d{3,5}$/.test(tokens[i])) {
      const rawDigits = tokens[i];
      const numVal = Number(rawDigits);
      const nextTok = tokens[i + 1];
      const hasFollowingVerse = nextTok && (VERSE_WORDS.has(nextTok) || /^\d{1,3}$/.test(nextTok));
      if (!hasFollowingVerse && numVal > 150) {
        const splits = buildMergedSplits(rawDigits);
        if (splits.length) {
          const primary = splits[0];
          let end = primary.start;
          let nextIdx = i + 1;
          const range = parseTrailingRange(tokens, nextIdx);
          if (range && range.end >= primary.start) {
            end = range.end;
            nextIdx = range.nextIdx;
          }
          return {
            chapter: primary.chapter,
            start: primary.start,
            endChapter: primary.chapter,
            end,
            chapterOnly: false,
            alternatives: splits.slice(1).map(s => ({
              chapter: s.chapter,
              start: s.start,
              endChapter: s.chapter,
              end: range && range.end >= s.start ? range.end : s.start
            })),
            nextIdx
          };
        }
      }
    }

    // Case 2: Optional chapter keyword ("chapter", "kapitulo", "kapitolo", "kabanata", repeated ok)
    let sawChapterWord = false;
    while (i < tokens.length && isChapterKeyword(tokens[i], true)) {
      sawChapterWord = true;
      i++;
    }

    // Parse chapter number
    const chapNum = parseSpokenNumber(tokens, i);
    if (!chapNum) {
      // Book + "chapter" with no number yet (e.g. "Let us open our Bible in John chapter.")
      if (sawChapterWord) {
        return { pendingOnly: true, expecting: 'chapter', nextIdx: i };
      }
      return null;
    }
    const chapter = chapNum.value;
    i += chapNum.consumed;

    // Allow up to 4 bridge words before an explicit verse keyword (e.g. "John chapter 1, let's read verse 1 to 10")
    let j = skipBridgeWords(tokens, i, 4);
    let sawVerseWord = false;
    if (isVerseKeyword(tokens, j)) {
      sawVerseWord = true;
      j = skipKeywords(tokens, j, isVerseKeyword);
    }

    // Case 2a: Explicit verse word or immediately following verse number
    let verseStart = null;
    let verseEnd = null;
    let afterVerseIdx = i;

    if (sawVerseWord) {
      if (j < tokens.length && /^\d{1,3}-\d{1,3}$/.test(tokens[j])) {
        const parts = tokens[j].split('-');
        verseStart = Number(parts[0]);
        verseEnd = Number(parts[1]);
        afterVerseIdx = j + 1;
      } else {
        const vNum = parseSpokenNumber(tokens, j);
        if (vNum) {
          verseStart = vNum.value;
          verseEnd = verseStart;
          afterVerseIdx = j + vNum.consumed;
        } else {
          // Book + Chapter + "verse" with no verse number yet (e.g. "Matthew chapter 4 verse...")
          return {
            chapter,
            start: 1,
            endChapter: chapter,
            end: 0,
            chapterOnly: true,
            sawChapterWord,
            expecting: 'verse',
            nextIdx: j
          };
        }
      }
    } else if (i < tokens.length) {
      if (/^\d{1,3}-\d{1,3}$/.test(tokens[i])) {
        const parts = tokens[i].split('-');
        verseStart = Number(parts[0]);
        verseEnd = Number(parts[1]);
        afterVerseIdx = i + 1;
      } else {
        const vNum = parseSpokenNumber(tokens, i);
        if (vNum) {
          verseStart = vNum.value;
          verseEnd = verseStart;
          afterVerseIdx = i + vNum.consumed;
        }
      }
    }

    if (verseStart !== null) {
      if (verseEnd === verseStart) {
        const range = parseTrailingRange(tokens, afterVerseIdx);
        if (range && range.end >= verseStart) {
          verseEnd = range.end;
          afterVerseIdx = range.nextIdx;
        }
      }
      return {
        chapter,
        start: verseStart,
        endChapter: chapter,
        end: verseEnd,
        chapterOnly: false,
        nextIdx: afterVerseIdx
      };
    }

    // Chapter-only reference (e.g. "Psalm 23", "Salmo 23", "Matthew chapter 4")
    return {
      chapter,
      start: 1,
      endChapter: chapter,
      end: 0,
      chapterOnly: true,
      sawChapterWord,
      nextIdx: i
    };
  }

  function buildMergedSplits(digits) {
    const out = [];
    // Try split points where chapter is 1..150 and verse is 1..176 (no leading zero on verse)
    for (let cut = 1; cut < digits.length; cut++) {
      const cStr = digits.slice(0, cut);
      const vStr = digits.slice(cut);
      if (vStr.startsWith('0')) continue;
      const chapter = Number(cStr);
      const start = Number(vStr);
      if (chapter >= 1 && chapter <= 150 && start >= 1 && start <= 176) {
        out.push({ chapter, start });
      }
    }
    // Prefer 2-digit verse for 3-digit numbers like 316 -> 3:16, 413 -> 4:13, 828 -> 8:28,
    // except when the 2-digit verse would be > 25 and 2-digit chapter + 1-digit verse is natural (like 231 -> 23:1 before 2:31).
    out.sort((a, b) => {
      const aScore = (a.chapter <= 30 ? 2 : 0) + (a.start <= 25 ? 2 : 0);
      const bScore = (b.chapter <= 30 ? 2 : 0) + (b.start <= 25 ? 2 : 0);
      return bScore - aScore || a.chapter - b.chapter;
    });
    return out;
  }

  function parseTrailingRange(tokens, idx) {
    let i = idx;
    if (i >= tokens.length) return null;
    if (tokens[i] === '-') {
      i++;
    } else if (RANGE_WORDS.has(tokens[i])) {
      i++;
      // Handle "hangtod sa 18" / "ngadto sa 18" / "hanggang sa 18"
      if (i < tokens.length && (tokens[i] === 'sa' || tokens[i] === 'verse' || tokens[i] === 'bersikulo' || tokens[i] === 'talata')) {
        i++;
      }
    } else {
      return null;
    }
    const endNum = parseSpokenNumber(tokens, i);
    if (!endNum) return null;
    return { end: endNum.value, nextIdx: i + endNum.consumed };
  }

  // Short aliases that could accidentally trigger on normal English/Tagalog/Cebuano words if not followed by chapter/verse
  const AMBIGUOUS_CHAPTER_ONLY = new Set(['ex', 'job', 'hob', 'mark', 'acts', 'rut', 'ruth', 'awit', 'gawa', 'buhat', 'tit', 'dan', 'jon', 'mal', 'hos', 'mic', 'nah', 'hab', 'hag', 'est', 'lev', 'num', 'gen', 'rom', 'gal', 'eph', 'col', 'heb', 'jas', 'rev', 'mt', 'mk', 'lk', 'jn', 'ps']);

  function formatRef(book, chapter, start, endChapter, end, chapterOnly) {
    const name = BOOK_NAMES[book - 1] || ('Book ' + book);
    if (chapterOnly) return name + ' ' + chapter;
    if (endChapter && endChapter !== chapter) return name + ' ' + chapter + ':' + start + '–' + endChapter + ':' + end;
    if (end && end !== start) return name + ' ' + chapter + ':' + start + '–' + end;
    return name + ' ' + chapter + ':' + start;
  }

  /**
   * Stateful parser for live speech streams.
   * Tracks { book, chapter, expecting: 'chapter' | 'verse' | null } across chunks
   * so split phrases like "John chapter" -> "1 verse" -> "1-10" resolve cleanly to John 1:1–10.
   */
  function parseStateful(rawText, prevState) {
    const state = prevState
      ? { book: prevState.book || null, chapter: prevState.chapter || null, expecting: prevState.expecting || null }
      : { book: null, chapter: null, expecting: null };

    const normalized = normalizeText(rawText);
    if (!normalized) return { references: [], state };
    const tokens = normalizeBookOrdinals(normalized.split(' '));
    const results = [];

    let i = 0;
    while (i < tokens.length) {
      // 1. Try matching a Bible book name at position i
      const bookMatch = matchBookAt(tokens, i, state.book);
      if (bookMatch) {
        const ref = parseRefNumbersAfterBook(tokens, i + bookMatch.consumed);
        if (ref && ref.pendingOnly) {
          // Heard "John chapter" (no chapter number yet) -> lock active book to John, clear old chapter!
          state.book = bookMatch.book;
          state.chapter = null;
          state.expecting = ref.expecting || 'chapter';
          i = ref.nextIdx;
          continue;
        }
        if (ref) {
          if (ref.chapterOnly && !ref.sawChapterWord && AMBIGUOUS_CHAPTER_ONLY.has(bookMatch.matched)) {
            i++;
            continue;
          }
          state.book = bookMatch.book;
          state.chapter = ref.chapter;
          state.expecting = ref.expecting || null;
          // If the speaker ended with "verse / verses / bersikulo" (no verse number yet), hold off emitting 1-3 preview so next chunk doesn't flicker
          if (ref.expecting === 'verse') {
            i = ref.nextIdx;
            continue;
          }
          const item = {
            book: bookMatch.book,
            bookName: BOOK_NAMES[bookMatch.book - 1],
            chapter: ref.chapter,
            start: ref.start,
            endChapter: ref.endChapter,
            end: ref.chapterOnly ? 0 : ref.end,
            chapterOnly: ref.chapterOnly,
            alternatives: ref.alternatives || [],
            contextual: false,
            matched: tokens.slice(i, ref.nextIdx).join(' '),
            reference: formatRef(bookMatch.book, ref.chapter, ref.start, ref.endChapter, ref.end, ref.chapterOnly)
          };
          results.push(item);
          i = ref.nextIdx;
          continue;
        }
        // Standalone non-ambiguous book name followed by nothing (e.g. "Open to Philippians") -> prime book
        if (!AMBIGUOUS_CHAPTER_ONLY.has(bookMatch.matched) && i + bookMatch.consumed === tokens.length) {
          state.book = bookMatch.book;
          state.chapter = null;
          state.expecting = 'chapter';
          i += bookMatch.consumed;
          continue;
        }
      }

      // 2. Continuation when state has an active book and we hear "chapter / kapitulo / kabanata" (or expecting === 'chapter')
      if (state.book && (isChapterKeyword(tokens[i], state.expecting === 'chapter') || (state.expecting === 'chapter' && (/^\d/.test(tokens[i]) || parseSpokenNumber(tokens, i))))) {
        const ref = parseRefNumbersAfterBook(tokens, i);
        if (ref && ref.pendingOnly) {
          state.expecting = 'chapter';
          i = ref.nextIdx;
          continue;
        }
        if (ref) {
          state.chapter = ref.chapter;
          state.expecting = ref.expecting || null;
          if (ref.expecting === 'verse') {
            i = ref.nextIdx;
            continue;
          }
          const item = {
            book: state.book,
            bookName: BOOK_NAMES[state.book - 1],
            chapter: ref.chapter,
            start: ref.start,
            endChapter: ref.endChapter,
            end: ref.chapterOnly ? 0 : ref.end,
            chapterOnly: ref.chapterOnly,
            alternatives: ref.alternatives || [],
            contextual: true,
            matched: tokens.slice(i, ref.nextIdx).join(' '),
            reference: formatRef(state.book, ref.chapter, ref.start, ref.endChapter, ref.end, ref.chapterOnly)
          };
          results.push(item);
          i = ref.nextIdx;
          continue;
        }
      }

      // 3. Follow-up verse reference using active book + chapter ("verse 17", "bersikulo disisyete", or bare "1-10" when expecting === 'verse')
      if (state.book && state.chapter && (isVerseKeyword(tokens, i) || (state.expecting === 'verse' && (/^\d/.test(tokens[i]) || parseSpokenNumber(tokens, i))))) {
        let j = isVerseKeyword(tokens, i) ? skipKeywords(tokens, i, isVerseKeyword) : i;
        let vStart = null;
        let vEnd = null;
        let nextIdx = j;
        if (j < tokens.length && /^\d{1,3}-\d{1,3}$/.test(tokens[j])) {
          const parts = tokens[j].split('-');
          vStart = Number(parts[0]);
          vEnd = Number(parts[1]);
          nextIdx = j + 1;
        } else {
          const vNum = parseSpokenNumber(tokens, j);
          if (vNum) {
            vStart = vNum.value;
            vEnd = vStart;
            nextIdx = j + vNum.consumed;
            const range = parseTrailingRange(tokens, nextIdx);
            if (range && range.end >= vStart) {
              vEnd = range.end;
              nextIdx = range.nextIdx;
            }
          }
        }
        if (vStart !== null) {
          results.push({
            book: state.book,
            bookName: BOOK_NAMES[state.book - 1],
            chapter: state.chapter,
            start: vStart,
            endChapter: state.chapter,
            end: vEnd,
            chapterOnly: false,
            alternatives: [],
            contextual: true,
            matched: tokens.slice(i, nextIdx).join(' '),
            reference: formatRef(state.book, state.chapter, vStart, state.chapter, vEnd, false)
          });
          state.expecting = null;
          i = nextIdx;
          continue;
        } else if (isVerseKeyword(tokens, i)) {
          // Heard trailing "verse" / "bersikulo" with no number yet -> wait for verse number in next chunk
          state.expecting = 'verse';
          i = j;
          continue;
        }
      }

      i++;
    }

    // Deduplicate identical references within the same utterance
    const deduped = [];
    const seen = new Set();
    for (const r of results) {
      const key = `${r.book}:${r.chapter}:${r.start}-${r.endChapter}:${r.end}`;
      if (!seen.has(key)) {
        seen.add(key);
        deduped.push(r);
      }
    }
    return { references: deduped, state };
  }

  /**
   * Stateless convenience wrapper for single-utterance parsing.
   */
  function parse(rawText, context) {
    return parseStateful(rawText, context).references;
  }

  // Spoken translation cues (e.g. "in Tagalog", "sa Cebuano", "Bisaya", "Visaya", "Binisaya", "in English")
  const TRANSLATION_PATTERNS = [
    { code: 'TCB', regex: /\b(?:in\s+tagalog|sa\s+tagalog|tagalog\s+version|tagalog|tagalong|tagalo|kagalog|intagalong|tcb|salita\s+ng\s+diyos|in\s+filipino|sa\s+filipino|filipino|nagalong)\b/i },
    { code: 'CEBOCB', regex: /\b(?:in\s+cebuano|sa\s+cebuano|cebuano\s+version|cebuano|sibuano|sibwano|sebuwano|sigono|in\s+bisaya|sa\s+bisaya|sa\s+visaya|sabi\s+saya|sebi\s+saya|bisaya|visaya|(?:nag|mag|pag|ga)?binisaya|(?:nag|mag|pag|ga)?vinisaya|cebocb|pulong\s+sa\s+dios)\b/i },
    { code: 'NIV', regex: /\b(?:in\s+english|sa\s+english|english\s+version|english|niv)\b/i }
  ];

  function detectTranslation(rawText) {
    const normalized = normalizeText(rawText);
    if (!normalized) return null;
    // If multiple appear, return the last one mentioned in the utterance
    let best = null;
    for (const p of TRANSLATION_PATTERNS) {
      const m = normalized.match(new RegExp(p.regex.source, 'gi'));
      if (m) {
        const idx = normalized.lastIndexOf(m[m.length - 1]);
        if (!best || idx > best.idx) best = { code: p.code, idx, matched: m[m.length - 1] };
      }
    }
    return best ? best.code : null;
  }

  return {
    parse,
    parseStateful,
    detectTranslation,
    BOOK_NAMES,
    normalizeText
  };
});
