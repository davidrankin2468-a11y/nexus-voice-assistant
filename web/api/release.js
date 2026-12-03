module.exports = async function release(_request, response) {
  try {
    const result = await fetch('https://api.github.com/repos/davidrankin2468-a11y/nexus-voice-assistant/releases/latest', {
      headers: { Accept: 'application/vnd.github+json' }
    });
    const data = result.ok ? await result.json() : {};
    const assets = new Set((data.assets || []).map(asset => asset.name));
    response.setHeader('Cache-Control', 'no-store');
    response.json({ available: assets.has('update.json') && assets.has('NexusVoiceSetup.exe') });
  } catch {
    response.status(503).json({ available: false });
  }
};
