async function getGameCookie(joinCode, joinRequest) {
  try {
    const response = await fetch(`/api/join/${joinCode}`, {
      method: "POST",
      credentials: "same-origin",
      headers: {
        "Content-Type": "application/json",
      },
      body: JSON.stringify(joinRequest),
    });

    const resu = await response.json();

    return {
      success: response.ok && resu.success === true,
      error: resu.error ?? null,
    };
  } catch (error) {
    console.error("Error joining game:", error);

    return {
      success: false,
      error: "Unable to communicate with the server.",
    };
  }
}
