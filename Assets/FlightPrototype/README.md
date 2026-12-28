# Flight prototype

After Unity refreshes the packages, select the root of an FA_N26 aircraft in the Hierarchy and choose **Jet Fighter > Setup Selected Aircraft for Flight**. Keep the aircraft root unanchored and ensure its visible mesh is a child of that root. A `Rigidbody` and the flight controller are added to the selected root. A tagged Main Camera is required for the Cinemachine chase view.

## Controls

The jet starts parked and stationary with a kinematic Rigidbody. E starts/stops the engine without applying thrust; W accelerates forward and S decelerates. Once the engine is on, drag the mouse up to raise the nose and down to lower it; Up/Down arrows pitch the aircraft too. Mouse vertical delta is applied directly as pitch angle, so slow drags register. Once moving fast enough, pitch controls climb and descent. A/D yaw and bank the jet; a left turn lowers the left wing and raises the right wing, and vice versa. The Cinemachine camera stays behind the jet, follows its heading, and keeps the aircraft framed. Space applies the airbrake and Left Shift adds afterburner thrust. On mobile, drag on the left side to steer and use the on-screen controls.

The aircraft starts with its engine off and throttle at zero. Press E to start, then hold W to accelerate. The setup command creates and assigns `DefaultFlightConfig.asset`; edit it to tune speed, maximum altitude, thrust, lift, stall speed, control rates, drag, and camera follow settings.

The prototype currently focuses on flying. Pilot entry/exit, cockpit view, and landing gear are not implemented yet.
